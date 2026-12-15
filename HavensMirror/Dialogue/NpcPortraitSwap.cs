using System;
using HavensMirror.Config;
using UnityEngine;
using UnityEngine.UI;

namespace HavensMirror.Dialogue
{
    /// <summary>
    /// Lives on the vanilla NPC bust Image (<c>DialogueController._bust</c>). Vanilla fills that Image
    /// asynchronously (addressables) and swaps it per emote, so instead of hooking every loader this
    /// checks once per frame, after vanilla's Update, whether the current NPC has a replacement in
    /// <c>gallery/_npcs/</c>. If it does, the replacement is shown; if not, the vanilla sprite is never touched.
    /// </summary>
    public sealed class NpcPortraitSwap : MonoBehaviour
    {
        private Image _image;
        private object _controller;
        private Sprite _applied;
        private Sprite _vanilla;
        private bool _vanillaPreserveAspect;
        private bool _loggedError;

        // The swap that most recently ran while its bust was on screen, for the switch hotkey.
        private static NpcPortraitSwap _showing;
        private static int _showingFrame = -1;
        private static string _showingNpc;

        /// <summary>
        /// The NPC whose portrait is on screen right now (dialogue open), or null. Only true for a bust
        /// that was updated this frame or the last one, so a closed dialogue never answers.
        /// </summary>
        public static string ShowingNpcName
        {
            get
            {
                if (_showing == null || _showing._image == null || !_showing._image.isActiveAndEnabled)
                    return null;
                if (Time.frameCount - _showingFrame > 1)
                    return null;
                return _showingNpc;
            }
        }

        public static void EnsureOn(Image bust, object dialogueController)
        {
            if (bust == null)
                return;

            NpcPortraitSwap swap = bust.GetComponent<NpcPortraitSwap>();
            if (swap == null)
            {
                swap = bust.gameObject.AddComponent<NpcPortraitSwap>();
                swap._image = bust;
                swap._vanillaPreserveAspect = bust.preserveAspect;
            }

            swap._controller = dialogueController;
        }

        private void OnEnable() => Apply();

        private void OnDisable()
        {
            if (ReferenceEquals(_showing, this))
            {
                _showing = null;
                _showingNpc = null;
            }
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            if (_image == null)
                return;

            try
            {
                Sprite current = _image.sprite;
                // ReferenceEquals: a replacement destroyed by Ctrl+F8 still counts as ours.
                bool ours = _applied != null && ReferenceEquals(current, _applied);
                if (!ours)
                {
                    _applied = null;
                    // Vanilla cleared the bust (or is still loading it) — nothing to replace yet.
                    if (current == null)
                        return;
                    _vanilla = current;
                }

                Sprite want = null;
                if (MirrorOptions.Enabled != null && MirrorOptions.Enabled.Value)
                {
                    string npcName = DialogueMirrorBinder.ReadNpcName(_controller);
                    if (!string.IsNullOrWhiteSpace(npcName))
                    {
                        _showing = this;
                        _showingFrame = Time.frameCount;
                        _showingNpc = npcName;
                    }

                    want = Plugin.NpcShelf?.Get(npcName, DialogueMirrorBinder.CurrentNpcLook);
                }

                if (want == null)
                {
                    if (ours)
                        RestoreVanilla();
                    return;
                }

                if (!ReferenceEquals(current, want))
                {
                    _image.sprite = want;
                    // Custom images can be any size: fit inside the vanilla frame without stretching.
                    _image.preserveAspect = true;
                    _applied = want;
                }
            }
            catch (Exception ex)
            {
                if (!_loggedError)
                {
                    _loggedError = true;
                    Plugin.Log?.LogWarning($"[NPC] Portrait swap failed: {ex.Message}");
                }
            }
        }

        private void RestoreVanilla()
        {
            _image.sprite = _vanilla;
            _image.preserveAspect = _vanillaPreserveAspect;
            _applied = null;
        }
    }
}
