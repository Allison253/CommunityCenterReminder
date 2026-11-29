using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CommunityCenterReminder;

/// <summary>Alerts the player when an acquired item can fill an empty Community Center bundle slot.</summary>
internal sealed class ModEntry : Mod
{
    /// <summary>The active mod instance, used by the inventory drawing hook.</summary>
    private static ModEntry? Instance;

    /// <summary>Only show one banner per distinct item per in-game day.</summary>
    private readonly HashSet<string> AlertedItemsToday = new();

    /// <summary>The current, unsubmitted Community Center requirements, indexed by qualified item ID.</summary>

    private readonly Dictionary<string, BundleMatch> NeededBundleItems = new();

    private bool eventsLoaded = false;
    private Harmony? harmony;

    public override void Entry(IModHelper helper)
    {

        Instance = this;

        // Only listen for SaveLoaded initially, because Game1.player doesn't exist yet
        helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
        harmony = new(this.ModManifest.UniqueID);
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        // 1. Unsubscribe from events first to prevent duplicate hookups if they return to title and reload
        this.Helper.Events.GameLoop.DayStarted -= this.OnDayStarted;
        this.Helper.Events.Player.InventoryChanged -= this.OnInventoryChanged; //will load in first day start, if relevant
       
        harmony?.UnpatchAll();

        eventsLoaded = false;

        // 2. Optional: Stop the mod entirely if they went the Joja route
        bool isJojaMember = Game1.player.mailReceived.Contains("JojaMember");

        bool hasCCUnlockMail = Game1.player.mailReceived.Contains("ccDoorUnlock");
        bool hasSeenCCIntro = Game1.player.eventsSeen.Contains("611439");
        bool hasSeenWizardIntro = Game1.player.eventsSeen.Contains("112");
        bool hasCompletedCC = Game1.player.hasCompletedCommunityCenter();

        Monitor.Log("Entering Community Center Reminder");
        if (isJojaMember)
        {
            //if they havent been introduced to the community center yet OR
            //they went the joja route (not sure why they;d have this installed
            Monitor.Log("Community Center Alert Mod Cancelled, player is Joja member");
            return;
 
        }

        if (hasCompletedCC){
            Monitor.Log("Community Center Alert Mod Cancelled, player has completed community center modifications");
            return;

        }

        if (hasCCUnlockMail && hasSeenCCIntro && hasSeenWizardIntro)
        {
            loadEvents();
        }
        else
        {
            load_firstdays_event(); //we are in the first days of a game, load event listener to listen for added quest
        }


        this.Helper.Events.GameLoop.DayStarted += this.OnDayStarted;


    }

    private void load_firstdays_event()
    {
        //if player is just starting and htecommunity center has not been loaded yet, load only the event lsitener for new quest added (look for 26)
        //once 26 is added, we load all other events!!
        if (harmony == null) return;

        harmony.Patch(
            original: AccessTools.Method(
                typeof(Event),
                "exitEvent"),
            postfix: new HarmonyMethod(
                typeof(EventPatch),
                nameof(EventPatch.exitEvents_PostFix))
        );
        EventPatch.ModInstance = this;
        harmony.PatchAll();
    }
    public void unLoadAllEvents()
    {
        //unload all events
        this.Helper.Events.GameLoop.DayStarted -= this.OnDayStarted;
        this.Helper.Events.Player.InventoryChanged -= this.OnInventoryChanged; //will load in first day start, if relevant

        //unload harmony
        harmony?.UnpatchAll(); //no checks for remove or add quest ID anymore, or for adding items to junimo note menu 

        //clear static classes
        JunimoNoteMenuPatch.ModInstance = null;

        eventsLoaded = false;
    }


    public void loadEvents()
    {
        if (eventsLoaded) return;
        
        this.Helper.Events.Player.InventoryChanged += this.OnInventoryChanged;

        if (harmony==null) return;
        harmony.Patch(
            original: AccessTools.Method(typeof(InventoryMenu), nameof(InventoryMenu.draw), new[] { typeof(SpriteBatch) })!,
            postfix: new HarmonyMethod(typeof(ModEntry), nameof(this.AfterInventoryMenuDraw))
        );
        harmony.Patch(
            original: AccessTools.Method(typeof(InventoryMenu), nameof(InventoryMenu.performHoverAction), new[] { typeof(int), typeof(int) })!,
            postfix: new HarmonyMethod(typeof(ModEntry), nameof(this.AfterInventoryHover))
        );
        harmony.Patch(
            original: AccessTools.Method(typeof(IClickableMenu),nameof(IClickableMenu.drawToolTip)),
            prefix: new HarmonyMethod(typeof(ModEntry),nameof(BeforeDrawToolTip))
        );
        harmony.Patch(
            original: AccessTools.Method(
                typeof(JunimoNoteMenu),
                "checkIfBundleIsComplete"),
            postfix: new HarmonyMethod(
                typeof(JunimoNoteMenuPatch),
                nameof(JunimoNoteMenuPatch.CheckIfBundleIsComplete_Postfix))
        );

        var method = AccessTools.Method(typeof(Farmer), "removeQuest");

        if (method is null)
        {
            Monitor.Log("Could not find Farmer.removeQuest!", LogLevel.Error);
            return;
        }

        harmony.Patch(
            original: AccessTools.Method(
                typeof(Farmer),
                "removeQuest"),
            postfix: new HarmonyMethod(
                typeof(FarmerPatch),
                nameof(FarmerPatch.removeQuest_Postfix))
        );

        JunimoNoteMenuPatch.ModInstance = this;
        FarmerPatch.ModInstance = this;
        harmony.PatchAll();

        eventsLoaded = true;
        this.FindCurrentNeededItems();//refreshes needed bundle items. do this on load and after submitting to the juminos
    }

   

    private static void BeforeDrawToolTip(Item hoveredItem,ref string hoverText)
    {
        if (Instance is null  || !Context.IsWorldReady|| hoveredItem is null)
        {
            return;
        }

        if (Instance.NeededBundleItems.TryGetValue(hoveredItem.QualifiedItemId, out BundleMatch? match) && hoveredItem.Quality >= match.MinimumQuality)
        {
            hoverText += "\n\n[Junimo Bundle Item]";
        }
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {

        this.AlertedItemsToday.Clear();

    }


    private void OnInventoryChanged(object? sender, InventoryChangedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        foreach (Item item in e.Added)
        {
            this.Monitor.Log($"Added: {item.DisplayName} | ID: {item.QualifiedItemId}",LogLevel.Info);
            // Coins are represented as a bundle requirement too, but this mod only alerts on items.
            if (string.IsNullOrWhiteSpace(item.QualifiedItemId))
                continue;

            if (item is not null && this.NeededBundleItems.TryGetValue(item.QualifiedItemId, out BundleMatch? match)
                && this.AlertedItemsToday.Add(item.QualifiedItemId)
                && item.Quality>=match.MinimumQuality)
            {
                string qualityText = match.MinimumQuality > 0
                    ? $" ({this.GetQualityName(match.MinimumQuality)} or better)"
                    : string.Empty;
                Game1.addHUDMessage(new HUDMessage(
                    $"Community Center: {item.DisplayName} is needed for {match.BundleName}{qualityText}!",
                    HUDMessage.newQuest_type
                ));
            }
                
        }
    }

    private static void NpcListChanged()
    {

    }
    /// <summary>Draws a translucent gold overlay on player-inventory slots whose items can fill an unsubmitted bundle slot.</summary>
    private static void AfterInventoryMenuDraw(InventoryMenu __instance, SpriteBatch b)
    {
        Instance?.DrawNeededItemHighlights(__instance, b);
    }


    private void OnLocationListChanged(object? sender, LocationListChangedEventArgs e)
    {
        // Iterate through every location that was just added
        foreach (GameLocation location in e.Added)
        {
            // Check if the unique internal name matches the Community Center
            if (location.Name == "CommunityCenter")
            {
                this.Monitor.Log("The Community Center location has been added to the game world!", LogLevel.Info);
                this.Monitor.Log("Loading Community Center Reminder MOD" , LogLevel.Info);
                loadEvents();
                this.Helper.Events.World.LocationListChanged -= this.OnLocationListChanged; //no longer need teh event!
            }
        }
    }

    private void DrawNeededItemHighlights(InventoryMenu inventoryMenu, SpriteBatch spriteBatch)
    {
        if (!Context.IsWorldReady || !inventoryMenu.playerInventory)
            return;

        int slotCount = Math.Min(inventoryMenu.inventory.Count, inventoryMenu.actualInventory.Count);
        for (int index = 0; index < slotCount; index++)
        {
            Item? item = inventoryMenu.actualInventory[index];
            if (item is not null
                && this.NeededBundleItems.TryGetValue(item.QualifiedItemId, out BundleMatch? match)
                && item.Quality >= match.MinimumQuality)
            {
                this.DrawSlotBorder(spriteBatch, inventoryMenu.inventory[index].bounds, Color.Orange, thickness: 5);
            }
        }
    }

    /// <summary>Draw a border without covering the inventory item's icon.</summary>
    private void DrawSlotBorder(SpriteBatch spriteBatch, Rectangle bounds, Color color, int thickness)
    {
        spriteBatch.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Y, bounds.Width, thickness), color);
        spriteBatch.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Bottom - thickness, bounds.Width, thickness), color);
        spriteBatch.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Y, thickness, bounds.Height), color);
        spriteBatch.Draw(Game1.staminaRect, new Rectangle(bounds.Right - thickness, bounds.Y, thickness, bounds.Height), color);
    }

    /// <summary>Add Community Center context to the standard item tooltip.</summary>
    private static void AfterInventoryHover(InventoryMenu __instance, int x, int y)
    {
        Instance?.AppendBundleTooltip(__instance, x, y);
    }

    private void AppendBundleTooltip(InventoryMenu inventoryMenu, int x, int y)
    {
        Item? item = inventoryMenu.getItemAt(x, y);
        if (item is null || NeededBundleItems.TryGetValue(item.QualifiedItemId, out BundleMatch? match))
        {
            return;
        }
            

        string message = $"Needed for Community Center: {match?.BundleName}";
        inventoryMenu.hoverText = string.IsNullOrEmpty(inventoryMenu.hoverText)
            ? message
            : $"{inventoryMenu.hoverText}{Environment.NewLine}{message}";
    }


    public void FindCurrentNeededItems()
    {

        NeededBundleItems.Clear();
        //https://stardewvalleywiki.com/Modding:Bundles
        foreach (KeyValuePair<string, string> entry in Game1.netWorldState.Value.BundleData)
        {
            string[] keyParts = entry.Key.Split('/');
            if (keyParts.Length != 2 || !int.TryParse(keyParts[1], out int bundleId))
                continue;

            string[] fields = entry.Value.Split('/');
            if (fields.Length < 3)
                continue;

            string area = keyParts[0];


            if (Game1.getLocationFromName("CommunityCenter") is CommunityCenter cc)
            {
                int areaID = CommunityCenter.getAreaNumberFromName(area);
                bool available = cc.shouldNoteAppearInArea(areaID);
                if (!available)
                {
                    continue;
                }
            }
            string bundleName = fields[0];
            string[] requirements = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);


            bool[] submitted = Game1.netWorldState.Value.Bundles.TryGetValue(bundleId, out bool[]? slots)
                ? slots
                : Array.Empty<bool>();

            // Requirements are stored as repeating: item ID, count, minimum quality.
            for (int index = 0; index + 2 < requirements.Length; index += 3)
            {
                int slotIndex = index / 3;
                if (slotIndex < submitted.Length && submitted[slotIndex])
                    continue;

                string requiredId = requirements[index];
                if (requiredId == "-1" || !int.TryParse(requirements[index + 2], out int minimumQuality) || !int.TryParse(requirements[index + 1], out int Quantity))
                    continue;

                BundleMatch item = new BundleMatch(bundleName, Quantity, minimumQuality);
                string qualifiedId=ItemRegistry.QualifyItemId(requiredId);

                if (!NeededBundleItems.ContainsKey(qualifiedId)){
                    NeededBundleItems.Add(qualifiedId, item);
                }
                else
                {
                    //if quality is lower, replace so we notify..
                    if (item.MinimumQuality < NeededBundleItems[qualifiedId].MinimumQuality)
                    {
                        NeededBundleItems[qualifiedId] = item;
                    }

                }
               

            }
        }
    }
    /// <summary>Finds the first unfilled active bundle slot that accepts the item.</summary>
    private bool TryFindUnsubmittedRequirement(Item item, out BundleMatch? match)
    {

        //for each item 

        //https://stardewvalleywiki.com/Modding:Bundles
        foreach (KeyValuePair<string, string> entry in Game1.netWorldState.Value.BundleData)
        {
            string[] keyParts = entry.Key.Split('/');
            if (keyParts.Length != 2 || !int.TryParse(keyParts[1], out int bundleId))
                continue;

            string[] fields = entry.Value.Split('/');
            if (fields.Length < 3)
                continue;

            string area = keyParts[0];
            

            if (Game1.getLocationFromName("CommunityCenter") is CommunityCenter cc)
            {
                int areaID = CommunityCenter.getAreaNumberFromName(area);
                bool available = cc.shouldNoteAppearInArea(areaID);
                if (!available)
                {
                    continue;
                }
            }
            string bundleName = fields[0];
            string[] requirements = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            

            bool[] submitted = Game1.netWorldState.Value.Bundles.TryGetValue(bundleId, out bool[]? slots)
                ? slots
                : Array.Empty<bool>();

            // Requirements are stored as repeating: item ID, count, minimum quality.
            for (int index = 0; index + 2 < requirements.Length; index += 3)
            {
                int slotIndex = index / 3;
                if (slotIndex < submitted.Length && submitted[slotIndex])
                    continue;

                string requiredId = requirements[index];
                if (requiredId == "-1" || !int.TryParse(requirements[index + 2], out int minimumQuality) || !int.TryParse(requirements[index+1], out int Quantity))
                    continue;

                if (item.QualifiedItemId == ItemRegistry.QualifyItemId(requiredId) && item.Quality >= minimumQuality)
                {
                    match = new BundleMatch(bundleName, Quantity, minimumQuality);
                    return true;
                    string test = area;
                }
            }
        }

        match = null;
        return false;
    }

    private string GetQualityName(int quality)
    {
        return quality switch
        {
            1 => "silver quality",
            2 => "gold quality",
            4 => "iridium quality",
            _ => "required quality"
        };
    }

    private sealed record BundleMatch(string BundleName, int QuantityNeeded, int MinimumQuality);
    private sealed record BundleItem (int bundleItemID, string BundleName,  int QuantityNeeded, int MinimumQuality);
}
