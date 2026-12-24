using System;
using SunhavenMods.Shared;
using TheVault.Patches;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheVault
{
    /// <summary>
    /// A separate MonoBehaviour that runs on a hidden GameObject.
    /// This survives the game's UIHandler.UnloadGame cleanup because:
    /// 1. It's marked DontDestroyOnLoad
    /// 2. It's hidden from Unity's hierarchy (HideFlags)
    /// 3. It's not a child of any game object the cleanup knows about
    /// </summary>
    public class PersistentUpdateRunner : MonoBehaviour
    {
        private float _characterSyncTimer = 0f;

        private const float CHARACTER_SYNC_INTERVAL = 0.75f;

        private void Awake()
        {
            // Hide this object from the game's cleanup routines
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            Plugin.Log?.LogDebug("[PersistentRunner] Created hidden persistent runner");
        }

        private void Update()
        {
            Plugin.TickAutoSave();

            // Deck layout needs a valid Screen size; Awake may run before that.
            Plugin.TryApplyDeckLayoutDefaults();

            // Handle hotkey detection for Vault UI (since VaultUI might be destroyed)
            CheckHotkeys();

            // Drain auto-deposit notifications off the pickup path (reduces lag)
            if (PlayerPatches.IsVaultLoaded)
                ItemPatches.DrainAutoDepositNotifications();

            // Character-switch survival fallback: if any hook missed, detect and correct active vault.
            _characterSyncTimer += Time.deltaTime;
            if (_characterSyncTimer >= CHARACTER_SYNC_INTERVAL)
            {
                _characterSyncTimer = 0f;
                PlayerPatches.TrySynchronizeCharacterContext();
            }
        }

        private void CheckHotkeys()
        {
            try
            {
                if (TextInputFocusGuard.ShouldDeferModHotkeys(Plugin.Log))
                    return;

                if (Plugin.GetVaultUI() == null) return;

                // Check for vault toggle key (with modifier)
                bool modifierHeld = !Plugin.StaticRequireCtrl ||
                    Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

                if (modifierHeld && Input.GetKeyDown(Plugin.StaticToggleKey))
                {
                    Plugin.ToggleMainVaultWindow();
                }

                // Check for alternative toggle key (no modifier - for Steam Deck)
                if (Plugin.StaticAltToggleKey != KeyCode.None && Input.GetKeyDown(Plugin.StaticAltToggleKey))
                {
                    Plugin.ToggleMainVaultWindow();
                }

                // Controller open/toggle (default LB+Y = JoystickButton4 held + JoystickButton3 down)
                if (Plugin.StaticControllerOpenEnabled
                    && Plugin.StaticControllerOpenModifier != KeyCode.None
                    && Plugin.StaticControllerOpenButton != KeyCode.None
                    && Input.GetKey(Plugin.StaticControllerOpenModifier)
                    && Input.GetKeyDown(Plugin.StaticControllerOpenButton))
                {
                    Plugin.ToggleMainVaultWindow();
                }

                // Check for HUD toggle key
                if (Input.GetKeyDown(Plugin.StaticHUDToggleKey))
                {
                    var vaultHUD = Plugin.GetVaultHUD();
                    vaultHUD?.Toggle();
                }

                if (Plugin.StaticQuickConvertKey != KeyCode.None && Input.GetKeyDown(Plugin.StaticQuickConvertKey))
                {
                    Plugin.TryQuickConvertHotkey();
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[PersistentRunner] Hotkey error: {ex.Message}");
            }
        }

        private void OnDestroy()
        {
            string sceneName = SceneManager.GetActiveScene().name ?? string.Empty;
            bool expectedTeardown = !Application.isPlaying || SceneHelpers.IsMenuScene(sceneName);
            if (expectedTeardown)
            {
                Plugin.Log?.LogDebug("[PersistentRunner] OnDestroy during app quit/menu unload (expected).");
            }
            else
            {
                Plugin.Log?.LogWarning("[PersistentRunner] OnDestroy outside quit/menu (unexpected).");
            }
        }
    }
}
