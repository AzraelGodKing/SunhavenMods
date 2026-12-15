using System;
using System.Collections.Generic;
using System.IO;
using HavensMirror.Config;
using UnityEngine;

namespace HavensMirror.Gallery
{
    /// <summary>
    /// Replacement portraits for NPCs, found lazily the first time each NPC is seen in dialogue.
    /// An NPC can have several portrait <em>sets</em> the player switches between in game:
    /// <list type="bullet">
    /// <item>images directly in <c>gallery/_npcs/&lt;NpcName&gt;/</c> are the "Default" set;</item>
    /// <item>each subfolder (<c>gallery/_npcs/&lt;NpcName&gt;/Witch/</c>) is a set named after it;</item>
    /// <item>a single <c>gallery/_npcs/&lt;NpcName&gt;.png</c> is a set when the folder has none.</item>
    /// </list>
    /// Each set uses the same look file names as the player gallery. The chosen set per NPC is saved in
    /// <see cref="NpcPortraitChoices"/>; "Original" keeps the vanilla portrait. An NPC with no images gets
    /// no sets, so its original portrait is left alone.
    /// </summary>
    public sealed class NpcPortraitShelf : IDisposable
    {
        internal const string DefaultSetName = "Default";

        private sealed class PortraitSet
        {
            public string Name;
            public string Folder;
            public List<string> Files;
            /// <summary>Null until first shown; empty when the images failed to load.</summary>
            public Dictionary<LookSlot, Sprite> Sprites;
        }

        private sealed class Entry
        {
            public string NpcName;
            public string Key;
            public readonly List<PortraitSet> Sets = new List<PortraitSet>();
        }

        // Keyed by GalleryPaths.LooseKey(npcName). A null value means "looked, nothing there".
        private readonly Dictionary<string, Entry> _byKey = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly List<Texture2D> _textures = new List<Texture2D>();

        // Called every frame by the portrait swap while a bust is on screen: skip the key/dictionary
        // work when the NPC name string has not changed.
        private string _lastName;
        private Entry _lastEntry;

        public Sprite Get(string npcName, LookSlot slot)
        {
            if (MirrorOptions.ReplaceNpcPortraits == null || !MirrorOptions.ReplaceNpcPortraits.Value)
                return null;

            Entry entry = EntryFor(npcName);
            if (entry == null || entry.Sets.Count == 0)
                return null;

            int index = ChosenIndex(entry);
            if (index < 0)
                return null; // "Original" chosen.

            PortraitSet set = entry.Sets[index];
            EnsureLoaded(entry, set);
            return set.Sprites.TryGetValue(slot, out Sprite sprite) ? sprite : null;
        }

        /// <summary>
        /// Move <paramref name="npcName"/> to the next (or previous) portrait set, wrapping through
        /// "Original". Saves the choice and returns a message for the player, or null when the NPC has
        /// no custom portraits.
        /// </summary>
        public string Cycle(string npcName, int direction)
        {
            Entry entry = EntryFor(npcName);
            if (entry == null || entry.Sets.Count == 0)
                return null;

            // Positions: -1 = Original, 0..n-1 = sets. Step through n+1 positions.
            int count = entry.Sets.Count + 1;
            int position = ChosenIndex(entry) + 1;
            position = ((position + (direction < 0 ? -1 : 1)) % count + count) % count;
            int index = position - 1;

            string choice = index < 0 ? NpcPortraitChoices.OriginalName : entry.Sets[index].Name;
            NpcPortraitChoices.Set(entry.Key, choice);

            string label = index < 0 ? "original portrait" : $"'{choice}'";
            Plugin.Log?.LogInfo($"[NPC] {entry.NpcName}: switched to {label} ({position + 1}/{count}).");
            return $"{entry.NpcName}: {label} ({position + 1}/{count})";
        }

        public void Clear()
        {
            var destroyed = new HashSet<Sprite>();
            foreach (Entry entry in _byKey.Values)
            {
                if (entry == null)
                    continue;

                foreach (PortraitSet set in entry.Sets)
                {
                    if (set.Sprites == null)
                        continue;

                    foreach (Sprite sprite in set.Sprites.Values)
                    {
                        if (sprite != null && destroyed.Add(sprite))
                            UnityEngine.Object.Destroy(sprite);
                    }
                }
            }

            _byKey.Clear();

            foreach (Texture2D tex in _textures)
            {
                if (tex != null)
                    UnityEngine.Object.Destroy(tex);
            }

            _textures.Clear();
            _lastName = null;
            _lastEntry = null;
        }

        public void Dispose() => Clear();

        private Entry EntryFor(string npcName)
        {
            if (string.IsNullOrWhiteSpace(npcName))
                return null;

            if (ReferenceEquals(npcName, _lastName))
                return _lastEntry;

            Entry entry = Resolve(npcName);
            _lastName = npcName;
            _lastEntry = entry;
            return entry;
        }

        /// <summary>Index into <see cref="Entry.Sets"/> of the chosen set, or -1 for "Original".</summary>
        private static int ChosenIndex(Entry entry)
        {
            string choice = NpcPortraitChoices.Get(entry.Key);
            if (string.IsNullOrEmpty(choice))
                return 0; // No choice yet: first set, like a single-set folder.

            if (GalleryPaths.LooseKey(choice) == GalleryPaths.LooseKey(NpcPortraitChoices.OriginalName))
                return -1;

            string wanted = GalleryPaths.LooseKey(choice);
            for (int i = 0; i < entry.Sets.Count; i++)
            {
                if (GalleryPaths.LooseKey(entry.Sets[i].Name) == wanted)
                    return i;
            }

            // The chosen set's folder was renamed or removed: fall back to the first set.
            return 0;
        }

        private Entry Resolve(string npcName)
        {
            string key = GalleryPaths.LooseKey(npcName);
            if (key.Length == 0)
                return null;

            if (_byKey.TryGetValue(key, out Entry cached))
                return cached;

            Entry entry = FindSets(npcName.Trim(), key);
            _byKey[key] = entry;
            return entry;
        }

        private Entry FindSets(string npcName, string key)
        {
            try
            {
                var entry = new Entry { NpcName = npcName, Key = key };
                string folder = GalleryPaths.ResolveNpcFolder(npcName);

                List<string> loose = GalleryPaths.ListImageFiles(folder);
                if (loose.Count > 0)
                    entry.Sets.Add(new PortraitSet { Name = DefaultSetName, Folder = folder, Files = loose });

                foreach (string sub in GalleryPaths.ListSubdirectoriesSorted(folder))
                {
                    List<string> files = GalleryPaths.ListImageFilesDeep(sub);
                    string setName = Path.GetFileName(sub);
                    // "Original" is reserved for the game's own portrait in the switch order.
                    if (GalleryPaths.LooseKey(setName) == GalleryPaths.LooseKey(NpcPortraitChoices.OriginalName))
                        continue;
                    if (files.Count > 0)
                        entry.Sets.Add(new PortraitSet { Name = setName, Folder = sub, Files = files });
                }

                if (entry.Sets.Count == 0)
                {
                    string single = GalleryPaths.FindNpcSingleImage(npcName);
                    if (single != null)
                    {
                        entry.Sets.Add(new PortraitSet
                        {
                            Name = DefaultSetName,
                            Folder = GalleryPaths.NpcRoot,
                            Files = new List<string> { single }
                        });
                    }
                }

                if (entry.Sets.Count == 0)
                {
                    EnsureEmptyFolder(folder, npcName);
                    Plugin.Log?.LogDebug($"[NPC] No images for '{npcName}' in '{folder}' — keeping the original portrait.");
                    return null;
                }

                var names = new List<string>();
                foreach (PortraitSet set in entry.Sets)
                    names.Add(set.Name);
                Plugin.Log?.LogInfo(
                    $"[NPC] '{npcName}' has {entry.Sets.Count} portrait set(s) in '{folder}': {string.Join(", ", names.ToArray())}.");
                return entry;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[NPC] Could not look for portraits for '{npcName}': {ex.Message}");
                return null;
            }
        }

        private void EnsureLoaded(Entry entry, PortraitSet set)
        {
            if (set.Sprites != null)
                return;

            set.Sprites = new Dictionary<LookSlot, Sprite>();
            try
            {
                if (SpriteShelf.LoadLooks(set.Files, set.Folder, set.Sprites, _textures, "[NPC]"))
                    Plugin.Log?.LogInfo($"[NPC] Showing '{set.Name}' portrait for '{entry.NpcName}' from '{set.Folder}'.");
                else
                    Plugin.Log?.LogWarning($"[NPC] No image in '{set.Folder}' could be loaded for '{entry.NpcName}'.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[NPC] Could not load '{set.Name}' portrait for '{entry.NpcName}': {ex.Message}");
            }
        }

        /// <summary>
        /// Create an empty gallery/_npcs/&lt;NpcName&gt;/ the first time an NPC is talked to, the same way
        /// player folders come from saves, so players can see the exact name to use.
        /// </summary>
        private static void EnsureEmptyFolder(string folder, string npcName)
        {
            if (MirrorOptions.CreateStarterFolders == null || !MirrorOptions.CreateStarterFolders.Value)
                return;
            if (Directory.Exists(folder))
                return;

            try
            {
                Directory.CreateDirectory(folder);
                Plugin.Log?.LogInfo($"[NPC] Created folder '{folder}' — add images there to replace {npcName}'s portrait.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogDebug($"[NPC] Could not create folder for '{npcName}': {ex.Message}");
            }
        }
    }
}
