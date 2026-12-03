using System.Collections.Generic;
using System.Text;
using GiftingAssistant.Data;
using SunhavenMods.Shared;
using UnityEngine;

namespace GiftingAssistant.Game
{
    /// <summary>
    /// Resolves which gifts to surface for an NPC: the player's preferred picks when set,
    /// otherwise the game's loved-then-liked lists. Roster rows show all preferred icons;
    /// Sun Haven Todo uses one random preferred (or loved/liked) icon via <see cref="ResolvePrimaryIconId"/>.
    /// With fog of war on (Display > FogOfWar), only gifts already given to the NPC are surfaced anywhere.
    /// </summary>
    public static class GiftSuggestionResolver
    {
        private sealed class IconPickCacheEntry
        {
            public string Signature;
            public int IconId;
        }

        private static readonly Dictionary<string, IconPickCacheEntry> PrimaryIconCache =
            new Dictionary<string, IconPickCacheEntry>(System.StringComparer.OrdinalIgnoreCase);

        /// <summary>Clears cached primary icon picks (window open, new in-game day).</summary>
        public static void ClearPrimaryIconCache()
        {
            PrimaryIconCache.Clear();
        }

        /// <summary>Drops the cached pick for one NPC (+Todo republish).</summary>
        public static void RefreshPrimaryIconForNpc(string npcName)
        {
            string key = GiftGameData.NormalizeNpcName(npcName);
            if (!string.IsNullOrEmpty(key))
                PrimaryIconCache.Remove(key);
        }

        /// <summary>
        /// Fog of war: the subset of <paramref name="ids"/> this NPC has been given. Returns every ID
        /// (as a copy) when fog of war is off.
        /// </summary>
        public static List<int> FilterDiscovered(string npcName, IList<int> ids)
        {
            var result = new List<int>();
            if (ids == null)
                return result;

            bool fog = Plugin.StaticFogOfWar;
            var manager = fog ? Plugin.GetManager() : null;
            string key = fog ? GiftGameData.NormalizeNpcName(npcName) : null;
            foreach (int id in ids)
            {
                if (id <= 0 || result.Contains(id))
                    continue;
                if (fog && (manager == null || !manager.IsGiftDiscovered(key, id)))
                    continue;
                result.Add(id);
            }
            return result;
        }

        /// <summary>Loved gift IDs the player may see (all of them unless fog of war hides some).</summary>
        public static List<int> VisibleLoved(string npcName, GiftNpcInfo info) =>
            FilterDiscovered(npcName, info?.LovedItemIds);

        /// <summary>Liked gift IDs the player may see (all of them unless fog of war hides some).</summary>
        public static List<int> VisibleLiked(string npcName, GiftNpcInfo info) =>
            FilterDiscovered(npcName, info?.LikedItemIds);

        /// <summary>All preferred gift IDs for roster row display; empty when none are set.</summary>
        public static List<int> ResolveDisplayGiftIds(GiftRosterEntry entry)
        {
            if (entry?.PreferredGiftIds == null || entry.PreferredGiftIds.Count == 0)
                return new List<int>();

            return FilterDiscovered(entry.NpcName, entry.PreferredGiftIds);
        }

        /// <summary>Preferred gift IDs if the player selected any, else loved-then-liked from the game.</summary>
        public static List<int> ResolveGiftIds(GiftRosterEntry entry)
        {
            var result = new List<int>();
            if (entry == null)
                return result;

            var preferred = ResolveDisplayGiftIds(entry);
            if (preferred.Count > 0)
                return preferred;

            var info = GiftGameData.GetNpcInfo(entry.NpcName);
            if (info != null)
            {
                AddRange(result, VisibleLoved(entry.NpcName, info));
                AddRange(result, VisibleLiked(entry.NpcName, info));
            }
            return result;
        }

        /// <summary>
        /// One random gift ID for Sun Haven Todo task icons only. Random among preferred gifts
        /// when several are set; otherwise random loved, then random liked. Cached per NPC until cleared.
        /// </summary>
        public static int ResolvePrimaryIconId(GiftRosterEntry entry, bool forceRefresh = false)
        {
            if (entry == null || string.IsNullOrEmpty(entry.NpcName))
                return -1;

            string key = GiftGameData.NormalizeNpcName(entry.NpcName);
            if (string.IsNullOrEmpty(key))
                return -1;

            string signature = BuildGiftSignature(entry);
            if (!forceRefresh &&
                PrimaryIconCache.TryGetValue(key, out IconPickCacheEntry cached) &&
                cached.Signature == signature)
                return cached.IconId;

            int iconId = PickRandomIconId(entry);
            PrimaryIconCache[key] = new IconPickCacheEntry { Signature = signature, IconId = iconId };
            return iconId;
        }

        /// <summary>Comma-separated names of up to <paramref name="max"/> suggested gifts.</summary>
        public static string ResolveGiftNames(GiftRosterEntry entry, int max)
        {
            var ids = ResolveGiftIds(entry);
            if (ids.Count == 0)
                return "";

            var sb = new StringBuilder();
            int count = ids.Count < max ? ids.Count : max;
            for (int i = 0; i < count; i++)
            {
                if (sb.Length > 0)
                    sb.Append(", ");
                sb.Append(ItemSearch.GetItemName(ids[i]) ?? $"#{ids[i]}");
            }
            if (ids.Count > count)
                sb.Append(", ...");
            return sb.ToString();
        }

        private static string BuildGiftSignature(GiftRosterEntry entry)
        {
            var sb = new StringBuilder();
            sb.Append(Plugin.StaticFogOfWar ? "f" : "o");
            var preferred = ResolveDisplayGiftIds(entry);
            if (preferred.Count > 0)
            {
                sb.Append("p:");
                AppendIds(sb, preferred);
            }
            else
            {
                sb.Append("a:");
                var info = GiftGameData.GetNpcInfo(entry.NpcName);
                if (info != null)
                {
                    AppendIds(sb, VisibleLoved(entry.NpcName, info));
                    sb.Append('|');
                    AppendIds(sb, VisibleLiked(entry.NpcName, info));
                }
            }

            return sb.ToString();
        }

        private static void AppendIds(StringBuilder sb, IList<int> ids)
        {
            if (ids == null)
                return;
            foreach (int id in ids)
            {
                if (id <= 0)
                    continue;
                sb.Append(id);
                sb.Append(',');
            }
        }

        private static int PickRandomIconId(GiftRosterEntry entry)
        {
            int preferred = PickRandomFromList(ResolveDisplayGiftIds(entry));
            if (preferred > 0)
                return preferred;

            var info = GiftGameData.GetNpcInfo(entry.NpcName);
            if (info == null)
                return -1;

            int loved = PickRandomFromList(VisibleLoved(entry.NpcName, info));
            if (loved > 0)
                return loved;

            return PickRandomFromList(VisibleLiked(entry.NpcName, info));
        }

        private static int PickRandomFromList(IList<int> ids)
        {
            if (ids == null || ids.Count == 0)
                return -1;

            var valid = new List<int>();
            foreach (int id in ids)
            {
                if (id > 0 && !valid.Contains(id))
                    valid.Add(id);
            }

            if (valid.Count == 0)
                return -1;
            if (valid.Count == 1)
                return valid[0];

            return valid[Random.Range(0, valid.Count)];
        }

        private static void AddRange(List<int> destination, List<int> source)
        {
            if (source == null)
                return;
            foreach (int id in source)
            {
                if (id > 0 && !destination.Contains(id))
                    destination.Add(id);
            }
        }
    }
}
