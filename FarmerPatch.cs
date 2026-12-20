using HarmonyLib;
using StardewValley;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CommunityCenterReminder
{
    [HarmonyPatch(typeof(Farmer))]
    internal static class FarmerPatch
    {

        internal static ModEntry? ModInstance;
        internal static void removeQuest_Postfix(object[] __args)
        {
            if (ModInstance is null)
                return;
            int questID = Convert.ToInt32(__args[0]);

            if (questID == 26)
            {
                //this should occur if palyer becomes joja member, or if player finishes community center/
                ModInstance.Monitor.Log("Removing all events related to Community Center");
                ModInstance.unLoadAllEvents();
                Game1.addHUDMessage(new HUDMessage(
                    $"Community Center item alerts unloaded",
                    HUDMessage.newQuest_type
                ));
            }
        }

    }
}
