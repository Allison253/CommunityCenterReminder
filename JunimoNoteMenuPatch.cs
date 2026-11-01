using HarmonyLib;
using StardewValley.Locations;
using StardewValley.Menus;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace CommunityCenterReminder
{
    [HarmonyPatch(typeof(JunimoNoteMenu))]
    internal static class JunimoNoteMenuPatch
    {
        internal static ModEntry? ModInstance;

        internal static void CheckIfBundleIsComplete_Postfix()
        {
            if (ModInstance is null)
                return;
            ModInstance.FindCurrentNeededItems();
            //this will cover newly opened areas, after we donate the function "should note appear in area" will immediately return yes If you just completed a bundle

        }
    }


}
