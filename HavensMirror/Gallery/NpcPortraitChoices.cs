using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SunhavenMods.Shared;

namespace HavensMirror.Gallery
{
    /// <summary>
    /// Which portrait set the player picked for each NPC, kept in
    /// <c>gallery/_npcs/portrait-choices.txt</c> as <c>NpcName = SetName</c> lines so the choice survives
    /// restarts and can be edited by hand. "Original" means the game's own portrait.
    /// </summary>
    internal static class NpcPortraitChoices
    {
        internal const string OriginalName = "Original";
        internal const string FileName = "portrait-choices.txt";

        // LooseKey(npc) -> set name.
        private static Dictionary<string, string> _choices;
        private static string _loadedFrom;

        public static string FilePath => Path.Combine(GalleryPaths.NpcRoot, FileName);

        public static string Get(string npcKey)
        {
            EnsureLoaded();
            return _choices.TryGetValue(npcKey, out string set) ? set : null;
        }

        public static void Set(string npcKey, string setName)
        {
            EnsureLoaded();
            _choices[npcKey] = setName;
            Save();
        }

        /// <summary>Forget the cached file so the next lookup re-reads it (Ctrl+F8 reload).</summary>
        public static void Invalidate()
        {
            _choices = null;
            _loadedFrom = null;
        }

        private static void EnsureLoaded()
        {
            string path = FilePath;
            if (_choices != null && string.Equals(_loadedFrom, path, StringComparison.Ordinal))
                return;

            _choices = new Dictionary<string, string>(StringComparer.Ordinal);
            _loadedFrom = path;

            try
            {
                if (!File.Exists(path))
                    return;

                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';')
                        continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;

                    string key = GalleryPaths.LooseKey(line.Substring(0, eq));
                    string set = line.Substring(eq + 1).Trim();
                    if (key.Length > 0 && set.Length > 0)
                        _choices[key] = set;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[NPC] Could not read '{path}': {ex.Message}");
            }
        }

        private static void Save()
        {
            string path = FilePath;
            try
            {
                CharacterSaveStore.EnsureDirectory(Path.GetDirectoryName(path));

                var keys = new List<string>(_choices.Keys);
                keys.Sort(StringComparer.Ordinal);

                var sb = new StringBuilder();
                sb.Append("# Haven's Mirror - portrait chosen for each NPC. The switch hotkey in dialogue updates this file.\n");
                sb.Append("# NpcName = folder name of the set, \"" + NpcPortraitShelf.DefaultSetName +
                          "\" for images directly in the NPC's folder, or \"" + OriginalName + "\" for the game's portrait.\n");
                foreach (string key in keys)
                    sb.Append(key).Append(" = ").Append(_choices[key]).Append('\n');

                File.WriteAllText(path, sb.ToString());
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[NPC] Could not save portrait choice to '{path}': {ex.Message}");
            }
        }
    }
}
