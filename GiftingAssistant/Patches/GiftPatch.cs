using System;
using GiftingAssistant.Game;
using HarmonyLib;

namespace GiftingAssistant.Patches
{
    /// <summary>
    /// Prefix + postfix on Wish.NPCAI.Gift(Item): when a rostered NPC is gifted, mark them as gifted
    /// today so the window updates and the row sinks immediately, and record the item for fog of war.
    /// </summary>
    public static class GiftPatch
    {
        /// <summary>Captures gaveGiftForDay before the gift so a refused second gift is not counted as a discovery.</summary>
        [HarmonyWrapSafe]
        public static void BeforeGift(object __instance, out int __state)
        {
            __state = -1;
            try
            {
                __state = GiftGameData.ReadGaveGiftForDay(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogDebug($"[GiftingAssistant] Error reading gift state: {ex.Message}");
            }
        }

        [HarmonyWrapSafe]
        public static void OnGiftGiven(object __instance, object __0, int __state)
        {
            try
            {
                if (__instance == null)
                    return;

                var npcType = __instance.GetType();
                var nameProp = AccessTools.Property(npcType, "OriginalName")
                               ?? AccessTools.Property(npcType, "ActualNPCName")
                               ?? AccessTools.Property(npcType, "NPCName")
                               ?? AccessTools.Property(npcType, "npcName")
                               ?? AccessTools.Property(npcType, "Name");

                string npcName = nameProp?.GetValue(__instance)?.ToString();
                npcName = GiftGameData.NormalizeNpcName(npcName);
                if (string.IsNullOrEmpty(npcName))
                    return;

                // Fog of war: only count the gift if the NPC had not already been gifted today
                // (the game refuses a second gift, so nothing about the item is learned).
                if (__state != 1)
                    Plugin.RecordGiftDiscovered(npcName, GiftGameData.GetItemId(__0));

                Plugin.MarkNpcGifted(npcName);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogDebug($"[GiftingAssistant] Error tracking gift: {ex.Message}");
            }
        }
    }
}
