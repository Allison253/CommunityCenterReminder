using CommunityCenterReminder;
using HarmonyLib;
using StardewValley;
using System;
using System.Text.RegularExpressions;

[HarmonyPatch(typeof(Event))]
internal class EventPatch
{

    internal static ModEntry? ModInstance;
    //public static void skipEvent_Postfix(Event __instance)
    //{
    //    if (ModInstance is null)
    //        return;
    //    int id = Convert.ToInt32(__instance.id);
    //    if (id == 112)
    //    {
    //        //ModInstance.loadEvents();
    //    }
    //}

    //public static void addSpecificTemporarySprite_Postfix(Event __instance, string key)
    //{
    //    if (ModInstance is null)
    //        return;
    //    if (key == "farmerForestVision")
    //    {
    //        ModInstance.loadEvents();
    //    }
    //}

    public static void exitEvents_PostFix(Event __instance)
    {
        int id = Convert.ToInt32(__instance.id);
        if (ModInstance is null)
            return;
        if (id == 112)
        {
            ModInstance.loadEvents();
            Game1.addHUDMessage(new HUDMessage(
                    $"Community Center item alerts loaded!",
                    HUDMessage.newQuest_type
                ));
        }
        return;
    }
}