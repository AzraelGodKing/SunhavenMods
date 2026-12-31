# Haven's Mirror

- **Nexus Mods:** [Haven's Mirror](https://www.nexusmods.com/sunhaven/mods/538) ([files tab](https://www.nexusmods.com/sunhaven/mods/538?tab=files); CI `nexus_file_group_id` **8035296**)
- **Thunderstore:** [HavensMirror](https://thunderstore.io/c/sun-haven/p/AzraelGodKing/HavensMirror/)

Drop-in PNG bust portraits for your farmer during dialogue, with an optional forced look for NPC portraits and seasonal outfits.

## Version

Published in [`docs/versions.json`](../docs/versions.json). Player-facing store text: [`thunderstore/README.md`](thunderstore/README.md).

## Default Behavior

- Drop PNG bust portraits into `BepInEx/plugins/HavensMirror/gallery/<CharacterName>/` (folders are created from your saves) or `gallery/_shared/`.
- Expected files: `spring.png`, `summer.png`, `autumn.png`, `winter.png`, `vows.png`, `shore.png`, `costume.png`.
- Names are matched loosely (case, `spring.png.png`, `.jpg`). Missing slots reuse the first image found; if no file uses a look name, the first image is used for every look. Any image size works.
- Empty character folders are ignored. Folder names match loosely, images in a subfolder of a character / `_shared` folder are found, and images placed directly in `gallery/` are the last fallback.
- The player bust only shows while an NPC portrait is on screen (not on Museum donation or other portrait-less popups) and hides when that portrait closes.
- Reload with **Ctrl+F8** (either Ctrl key; configurable).
- Optional `ForcedLook` overrides NPC dialogue bust season / special outfit.
- NPC portraits: images in `gallery/_npcs/<NpcName>/` (same look file names) or a single `gallery/_npcs/<NpcName>.png` replace that NPC's dialogue portrait. NPCs with no images keep their original portrait. An empty folder is created for each NPC you talk to, so the exact name is visible. The image is fitted inside the vanilla bust frame (aspect kept) and is used for every emote. Toggle with `NPCs.ReplaceNpcPortraits`; folder name is `NPCs.NpcFolderName`.
- Player dialogue portrait: fixed height (`Layout.PlayerPortraitHeightPercent`, default 45% of screen height, 20–70), width from the image aspect (max 30% of screen width), standing on the bottom-left of the screen and drawn behind the dialogue box. It does not copy the NPC bust size/offset (vanilla `SetNativeSize`s each NPC sprite), so it stays the same for every NPC.
- Several portraits per NPC: images directly in the NPC folder are the "Default" set, and each subfolder (`gallery/_npcs/Lynn/Witch/`) is another named set. While that NPC's portrait is on screen, **Ctrl+F7** (`NPCs.SwitchNpcPortraitKey` / `SwitchNpcPortraitModifier`) cycles sets, then the original portrait, then wraps; hold Shift to go back. Choices persist per NPC in `gallery/_npcs/portrait-choices.txt` (`NpcName = SetName`, `Default` or `Original`), re-read on Ctrl+F8. Sets load lazily the first time they are shown.

## Config

File: `Sun Haven/BepInEx/config/HavensMirror.cfg`

## Notes

- This README is for repo maintainers.
- Independent suite implementation inspired by the *idea* of Nexus Sun Haven #329 (Self Portrait) — original code, names, assets, and layout.
- Shipped release notes: repo root [`CHANGELOG.md`](../CHANGELOG.md), [`docs/versions.json`](../docs/versions.json).
