using System;
using System.Collections.Generic;
using System.IO;
using HavensMirror.Config;
using UnityEngine;

namespace HavensMirror.Gallery
{
    /// <summary>
    /// Replacement portraits for NPCs, loaded lazily the first time each NPC is seen in dialogue.
    /// Looks in <c>gallery/_npcs/&lt;NpcName&gt;/</c> (same look file names as the player gallery,
    /// nested subfolders allowed), then for a single <c>gallery/_npcs/&lt;NpcName&gt;.png</c>.
    /// An NPC with no images gets no entry, so its original portrait is left alone.
    /// </summary>
    public sealed class NpcPortraitShelf : IDisposable
    {
        private sealed class Entry
        {
            public readonly Dictionary<LookSlot, Sprite> Sprites = new Dictionary<LookSlot, Sprite>();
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
            if (string.IsNullOrWhiteSpace(npcName))
                return null;

            Entry entry;
            if (ReferenceEquals(npcName, _lastName))
            {
                entry = _lastEntry;
            }
            else
            {
                entry = Resolve(npcName);
                _lastName = npcName;
                _lastEntry = entry;
            }

            if (entry == null)
                return null;

            return entry.Sprites.TryGetValue(slot, out Sprite sprite) ? sprite : null;
        }

        public void Clear()
        {
            var destroyed = new HashSet<Sprite>();
            foreach (Entry entry in _byKey.Values)
            {
                if (entry == null)
                    continue;

                foreach (Sprite sprite in entry.Sprites.Values)
                {
                    if (sprite != null && destroyed.Add(sprite))
                        UnityEngine.Object.Destroy(sprite);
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

        private Entry Resolve(string npcName)
        {
            string key = GalleryPaths.LooseKey(npcName);
            if (key.Length == 0)
                return null;

            if (_byKey.TryGetValue(key, out Entry cached))
                return cached;

            Entry entry = Load(npcName.Trim());
            _byKey[key] = entry;
            return entry;
        }

        private Entry Load(string npcName)
        {
            try
            {
                var entry = new Entry();
                string folder = GalleryPaths.ResolveNpcFolder(npcName);
                List<string> files = GalleryPaths.ListImageFilesDeep(folder);
                if (files.Count > 0 && SpriteShelf.LoadLooks(files, folder, entry.Sprites, _textures, "[NPC]"))
                {
                    Plugin.Log?.LogInfo($"[NPC] Replacing '{npcName}' portrait with images from '{Path.GetDirectoryName(files[0])}'.");
                    return entry;
                }

                string single = GalleryPaths.FindNpcSingleImage(npcName);
                if (single != null
                    && SpriteShelf.LoadLooks(new List<string> { single }, GalleryPaths.NpcRoot, entry.Sprites, _textures, "[NPC]"))
                {
                    Plugin.Log?.LogInfo($"[NPC] Replacing '{npcName}' portrait with '{single}'.");
                    return entry;
                }

                EnsureEmptyFolder(folder, npcName);
                Plugin.Log?.LogDebug($"[NPC] No images for '{npcName}' in '{folder}' — keeping the original portrait.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[NPC] Could not load portrait for '{npcName}': {ex.Message}");
            }

            return null;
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
