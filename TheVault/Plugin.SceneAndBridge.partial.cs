using SunhavenMods.Shared;
using TheVault.Modding;
using UnityEngine.SceneManagement;

namespace TheVault
{
    /// <summary>Scene transitions + <see cref="VaultModApiBridge.OnVaultLoaded"/> wire-up (split from <see cref="Plugin"/> for maintainability).</summary>
    public partial class Plugin
    {
        private static void OnVaultDataLoaded()
        {
            try
            {
                VaultModApiBridge.NotifyVaultLoaded();
            }
            catch (System.Exception ex)
            {
                Log?.LogWarning($"[The Vault] Failed to raise OnVaultLoaded bridge event: {ex.Message}");
            }
        }

        /// <summary>
        /// Fallback if Harmony <c>HomeMenu</c> / <c>TitleScreen.Start</c> miss a return-to-menu scene load.
        /// Vault loading stays on <c>OnPlayerInitialized</c>.
        /// </summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                Log.LogDebug($"[SceneChange] Scene loaded: '{scene.name}' (mode: {mode})");

                bool isMenuScene = SceneHelpers.IsMenuScene(scene.name);

                if (isMenuScene && !_wasInMenuScene)
                {
                    Log.LogDebug($"Menu scene detected (sceneLoaded fallback): {scene.name}");
                    Patches.PlayerPatches.SaveAndReset();
                }
                _wasInMenuScene = isMenuScene;
            }
            catch (System.Exception ex)
            {
                Log.LogError($"Error in OnSceneLoaded: {ex.Message}");
            }
        }
    }
}
