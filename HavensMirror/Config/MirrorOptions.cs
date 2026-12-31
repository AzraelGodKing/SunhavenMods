using BepInEx.Configuration;
using UnityEngine;

namespace HavensMirror.Config
{
    /// <summary>
    /// BepInEx config bindings for Haven's Mirror.
    /// </summary>
    public static class MirrorOptions
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<string> GalleryFolderName { get; private set; }
        public static ConfigEntry<string> SharedFolderName { get; private set; }
        public static ConfigEntry<string> ForcedLook { get; private set; }
        public static ConfigEntry<KeyCode> ReloadModifier { get; private set; }
        public static ConfigEntry<KeyCode> ReloadKey { get; private set; }
        public static ConfigEntry<bool> NotifyOnReload { get; private set; }
        public static ConfigEntry<bool> CreateStarterFolders { get; private set; }
        public static ConfigEntry<bool> ReplaceNpcPortraits { get; private set; }
        public static ConfigEntry<string> NpcFolderName { get; private set; }
        public static ConfigEntry<KeyCode> SwitchNpcPortraitModifier { get; private set; }
        public static ConfigEntry<KeyCode> SwitchNpcPortraitKey { get; private set; }
        public static ConfigEntry<bool> NotifyOnNpcPortraitSwitch { get; private set; }
        public static ConfigEntry<int> PlayerPortraitHeightPercent { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind(
                "General",
                "Enabled",
                true,
                "Master switch for Haven's Mirror. When false, dialogue busts and look overrides are untouched.");

            GalleryFolderName = config.Bind(
                "General",
                "GalleryFolderName",
                "gallery",
                "Folder name under the plugin directory that holds per-character portrait subfolders.");

            SharedFolderName = config.Bind(
                "General",
                "SharedFolderName",
                "_shared",
                "Subfolder used when the active character has no portrait folder of their own.");

            ForcedLook = config.Bind(
                "General",
                "ForcedLook",
                "",
                "Optional look override for NPC dialogue busts and seasonal NPC outfits. " +
                "One of: Spring, Summer, Autumn, Winter, Vows, Shore, Costume. Leave blank to use the game calendar.");

            ReloadModifier = config.Bind(
                "Hotkeys",
                "ReloadModifier",
                KeyCode.LeftControl,
                "Modifier held with ReloadKey to refresh portrait PNGs from disk. Set to None to require only ReloadKey.");

            ReloadKey = config.Bind(
                "Hotkeys",
                "ReloadKey",
                KeyCode.F8,
                "Key that reloads gallery PNGs when pressed with ReloadModifier (if set).");

            NotifyOnReload = config.Bind(
                "Hotkeys",
                "NotifyOnReload",
                true,
                "Show an in-game notification after a successful gallery reload.");

            CreateStarterFolders = config.Bind(
                "General",
                "CreateStarterFolders",
                true,
                "When true: create gallery/_shared (with HOWTO.txt) and auto-create empty gallery/<CharacterName>/ folders from your game saves.");

            ReplaceNpcPortraits = config.Bind(
                "NPCs",
                "ReplaceNpcPortraits",
                true,
                "When true: an NPC's dialogue portrait is replaced by images in gallery/<NpcFolderName>/<NpcName>/. " +
                "NPCs with no images there keep their original portrait.");

            NpcFolderName = config.Bind(
                "NPCs",
                "NpcFolderName",
                "_npcs",
                "Subfolder of the gallery folder that holds one folder per NPC (e.g. gallery/_npcs/Lynn/spring.png). " +
                "Each subfolder of an NPC's folder (e.g. gallery/_npcs/Lynn/Witch/) is another portrait you can switch to.");

            SwitchNpcPortraitModifier = config.Bind(
                "NPCs",
                "SwitchNpcPortraitModifier",
                KeyCode.LeftControl,
                "Modifier held with SwitchNpcPortraitKey. Set to None to require only SwitchNpcPortraitKey.");

            SwitchNpcPortraitKey = config.Bind(
                "NPCs",
                "SwitchNpcPortraitKey",
                KeyCode.F7,
                "While talking to an NPC, switch to their next custom portrait (then the original, then around again). " +
                "Also hold Shift to go back. The choice is remembered per NPC. Set to None to turn the hotkey off.");

            NotifyOnNpcPortraitSwitch = config.Bind(
                "NPCs",
                "NotifyOnNpcPortraitSwitch",
                true,
                "Show an in-game notification naming the portrait you switched to.");

            PlayerPortraitHeightPercent = config.Bind(
                "Layout",
                "PlayerPortraitHeightPercent",
                45,
                new ConfigDescription(
                    "Height of your dialogue portrait as a percent of the screen height. " +
                    "The portrait stands on the bottom of the screen, behind the dialogue box, at the same size for every NPC.",
                    new AcceptableValueRange<int>(20, 70)));
        }
    }
}
