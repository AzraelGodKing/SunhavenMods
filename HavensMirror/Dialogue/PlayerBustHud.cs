using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using HavensMirror.Config;
using HavensMirror.Gallery;
using HavensMirror.Look;
using UnityEngine;
using UnityEngine.UI;

namespace HavensMirror.Dialogue
{
    /// <summary>
    /// Draws the player's gallery bust on the LEFT half of the dialogue screen.
    /// Vanilla <c>DialogueController._bust</c> lives under <c>BustOffset</c> at a right-biased
    /// anchored X (~512). Parenting under that node (or mirroring NPC X) stacks the player on
    /// the NPC. Placement: fixed left X, bottom edge on the bottom of the screen, height a fixed
    /// share of the screen (config) with width from sprite aspect (full-body PNGs — never
    /// SetNativeSize / never mask-crop). Size and Y deliberately do NOT follow the NPC bust:
    /// vanilla SetNativeSize()s every NPC sprite and adds a per-NPC offset, so copying it made
    /// the player portrait grow, shrink and jump between NPCs (AZR-751).
    /// Draw order: inserted just before the dialogue box's branch so the box (and its text)
    /// draws over the portrait, like vanilla NPC busts.
    /// </summary>
    public sealed class PlayerBustHud : MonoBehaviour
    {
        private const float LeftMargin = 24f;
        private const float LeftFraction = 0.15f;
        private const float FallbackAspect = 0.83f;
        /// <summary>Longer than vanilla's 0.02s CancelDialogue hide delay.</summary>
        private const float HideCheckDelay = 0.1f;
        private const int DefaultHeightPercent = 45;
        /// <summary>Wide portraits are shrunk so they never take more than this share of the screen width.</summary>
        private const float MaxWidthFraction = 0.3f;
        /// <summary>How long Present waits for the NPC bust to appear before giving up.</summary>
        private const float NpcWaitSeconds = 3f;

        private static PlayerBustHud _instance;
        private static bool _loggedLayout;

        public static PlayerBustHud Instance => _instance;

        private Image _image;
        private RectTransform _rect;
        private bool _ready;
        private Image _npcBust;
        private Image _dialogueBox;
        private Coroutine _relayoutRoutine;
        private Coroutine _hideRoutine;
        // Last inputs PlaceOnLeftHalf used; the visibility watch re-lays out when they change
        // (window resize, UI scale, or a scale tween on the dialogue UI that was mid-way at Present).
        private Vector3 _laidOutParentScale;
        private int _laidOutScreenW;
        private int _laidOutScreenH;
        private int _laidOutHeightPercent;

        /// <summary>
        /// Attach to the DialogueController host (preferred) or any dialogue UI root.
        /// </summary>
        public static PlayerBustHud EnsureOn(GameObject host)
        {
            if (host == null)
                return null;

            if (_instance != null && _instance.gameObject != null)
                return _instance;

            var existing = host.GetComponent<PlayerBustHud>();
            if (existing != null)
            {
                _instance = existing;
                return existing;
            }

            var hud = host.AddComponent<PlayerBustHud>();
            _instance = hud;
            return hud;
        }

        private void Awake()
        {
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        /// <summary>
        /// Cache the vanilla NPC bust Image (DialogueController._bust) used as the size/Y template.
        /// </summary>
        public void BindNpcBust(Image npcBust)
        {
            if (npcBust == null)
                return;

            _npcBust = npcBust;
        }

        private bool TryResolveNpcBust()
        {
            if (_npcBust != null && _dialogueBox != null)
                return true;

            try
            {
                Type dialogueType = AccessTools.TypeByName("Wish.DialogueController")
                                     ?? AccessTools.TypeByName("DialogueController");
                if (dialogueType == null)
                    return _npcBust != null;

                object controller = null;
                FieldInfo instanceField = AccessTools.Field(dialogueType, "Instance");
                if (instanceField != null)
                    controller = instanceField.GetValue(null);

                if (controller == null)
                {
                    PropertyInfo instanceProp = AccessTools.Property(dialogueType, "Instance");
                    if (instanceProp != null)
                        controller = instanceProp.GetValue(null, null);
                }

                if (controller == null)
                    return _npcBust != null;

                if (_dialogueBox == null)
                {
                    FieldInfo boxField = AccessTools.Field(dialogueType, "_dialogueBox");
                    if (boxField != null)
                        _dialogueBox = boxField.GetValue(controller) as Image;
                }

                if (_npcBust != null)
                    return true;

                FieldInfo bustField = AccessTools.Field(dialogueType, "_bust")
                                      ?? AccessTools.Field(dialogueType, "bust")
                                      ?? AccessTools.Field(dialogueType, "Bust");
                if (bustField != null)
                    _npcBust = bustField.GetValue(controller) as Image;

                if (_npcBust == null)
                {
                    PropertyInfo bustProp = AccessTools.Property(dialogueType, "Bust");
                    if (bustProp != null)
                        _npcBust = bustProp.GetValue(controller, null) as Image;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogDebug($"[Dialogue] Resolve NPC bust: {ex.Message}");
            }

            return _npcBust != null;
        }

        private void EnsureVisual()
        {
            if (_ready && _image != null && _rect != null)
                return;

            try
            {
                TryResolveNpcBust();

                RectTransform layoutParent = ResolveLayoutParent();
                Transform parent = layoutParent != null ? (Transform)layoutParent : transform;

                var go = new GameObject("HavensMirror_PlayerBust", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(parent, false);
                _image = go.GetComponent<Image>();
                _rect = go.GetComponent<RectTransform>();

                _image.type = Image.Type.Simple;
                _image.preserveAspect = true;
                _image.raycastTarget = false;
                _image.color = Color.white;
                // Never mask/crop full-body gallery PNGs.
                var mask = go.GetComponent<RectMask2D>();
                if (mask != null)
                    UnityEngine.Object.Destroy(mask);
                go.AddComponent<BustVisibilityWatch>().Hud = this;
                go.SetActive(false);

                PlaceOnLeftHalf();
                _ready = _image != null;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[Dialogue] PlayerBustHud setup failed: {ex.Message}");
                _ready = false;
            }
        }

        /// <summary>
        /// Lowest common ancestor of the NPC bust and the dialogue box, plus the child of it that
        /// holds the box. Inserting the player bust right before that child puts it behind the box
        /// (and its text) in draw order, the way vanilla NPC busts sit. False when either is unknown.
        /// </summary>
        private bool TryResolveBehindBox(out RectTransform parent, out Transform boxBranch)
        {
            parent = null;
            boxBranch = null;
            if (_npcBust == null || _dialogueBox == null)
                return false;

            Transform box = _dialogueBox.transform;
            for (Transform a = _npcBust.transform.parent; a != null; a = a.parent)
            {
                if (!box.IsChildOf(a))
                    continue;

                // Bust drawn inside the box itself — no sibling slot behind it.
                if (a == box || !(a is RectTransform rt) || IsBustOffset(rt) || IsUnderBustOffset(rt))
                    return false;

                Transform branch = box;
                while (branch.parent != a)
                    branch = branch.parent;

                parent = rt;
                boxBranch = branch;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Common parent of NPC bust and dialogue box when known, else root canvas (or
        /// DialogueController) — never BustOffset / never NPC's parent.
        /// </summary>
        private RectTransform ResolveLayoutParent()
        {
            TryResolveNpcBust();

            if (TryResolveBehindBox(out RectTransform behindBoxParent, out _))
                return behindBoxParent;

            Canvas canvas = null;
            if (_npcBust != null)
                canvas = _npcBust.GetComponentInParent<Canvas>();
            if (canvas == null)
                canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                canvas = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;

            RectTransform canvasRect = canvas != null ? canvas.transform as RectTransform : null;
            if (canvasRect != null && !IsBustOffset(canvasRect))
                return canvasRect;

            // DialogueController host (this component) — still never BustOffset.
            if (transform is RectTransform hostRect && !IsBustOffset(hostRect) && !IsUnderBustOffset(hostRect))
                return hostRect;

            // Walk up from NPC past BustOffset to a safe ancestor.
            if (_npcBust != null)
            {
                Transform t = _npcBust.transform.parent;
                while (t != null)
                {
                    if (t is RectTransform rt && !IsBustOffset(rt) && !string.Equals(t.name, "Bust", StringComparison.OrdinalIgnoreCase))
                    {
                        // Prefer the first non-offset ancestor that is not the NPC image itself.
                        if (t != _npcBust.transform)
                            return rt;
                    }

                    t = t.parent;
                }
            }

            return transform as RectTransform;
        }

        private static bool IsBustOffset(Transform t)
        {
            return t != null && t.name != null
                   && t.name.IndexOf("BustOffset", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsUnderBustOffset(Transform t)
        {
            while (t != null)
            {
                if (IsBustOffset(t))
                    return true;
                t = t.parent;
            }

            return false;
        }

        /// <summary>
        /// Screen-space left placement under root Canvas (never BustOffset).
        /// X from Screen.width * LeftFraction — not from parent rect xMin (the 'UI' node can be
        /// right-biased; left-of-UI still stacks on the NPC). Y/size from NPC only.
        /// </summary>
        private void PlaceOnLeftHalf()
        {
            if (_rect == null || _image == null)
                return;

            RectTransform layoutParent = ResolveLayoutParent();
            Canvas canvas = layoutParent != null ? layoutParent.GetComponentInParent<Canvas>() : null;
            if (canvas != null && canvas.rootCanvas != null)
                canvas = canvas.rootCanvas;

            if (layoutParent != null && _rect.parent != layoutParent)
                _rect.SetParent(layoutParent, false);

            // Center anchors: anchoredPosition is parent-local, filled from screen points below.
            _rect.anchorMin = new Vector2(0.5f, 0.5f);
            _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.localScale = Vector3.one;
            _rect.localRotation = Quaternion.identity;

            Camera eventCam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                eventCam = canvas.worldCamera;

            // Size is chosen in screen pixels, then converted to parent-local units so the in-game
            // UI scale (canvas scale factor) does not change how big the portrait looks.
            float unitsToPx = CanvasUnitsToPixels(layoutParent, eventCam);
            Vector2 sizePx = ResolvePlayerSizePixels();
            Vector2 size = sizePx / unitsToPx;
            _rect.sizeDelta = size;

            float halfWidthPx = sizePx.x * 0.5f;
            float screenX = Mathf.Max(Screen.width * LeftFraction, halfWidthPx + LeftMargin);
            // Hard cap: stay in the left 45% of the screen.
            float screenMaxX = Screen.width * 0.45f - halfWidthPx;
            if (screenX > screenMaxX)
                screenX = Mathf.Max(halfWidthPx + LeftMargin, screenMaxX);

            // Stand on the bottom of the screen like vanilla busts; the dialogue box draws over
            // the lower part. Never follow the NPC's per-sprite height/offset (AZR-751).
            float screenY = sizePx.y * 0.5f;

            Vector2 screenPoint = new Vector2(screenX, screenY);
            Vector2 localPoint;
            if (layoutParent != null
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    layoutParent, screenPoint, eventCam, out localPoint))
            {
                // localPoint is relative to the parent's pivot; center anchors measure from the
                // parent's rect center. Same thing for the root canvas, not for a pivoted panel.
                _rect.anchoredPosition = localPoint - layoutParent.rect.center;
            }
            else
            {
                // Fallback if conversion fails: bottom-left of parent rect (still never NPC.x).
                Rect canvasRect = layoutParent != null
                    ? layoutParent.rect
                    : new Rect(-960f, -540f, 1920f, 1080f);
                float x = canvasRect.xMin + canvasRect.width * LeftFraction - canvasRect.center.x;
                float y = canvasRect.yMin + size.y * 0.5f - canvasRect.center.y;
                _rect.anchoredPosition = new Vector2(x, y);
            }

            _image.type = Image.Type.Simple;
            _image.color = Color.white;
            _image.preserveAspect = true;
            _image.raycastTarget = false;
            ApplyDrawOrder();

            _laidOutParentScale = layoutParent != null ? layoutParent.lossyScale : Vector3.one;
            _laidOutScreenW = Screen.width;
            _laidOutScreenH = Screen.height;
            _laidOutHeightPercent = HeightPercent();
        }

        /// <summary>
        /// Behind the dialogue box when its branch shares our parent; otherwise on top of the
        /// fallback parent (root canvas) as before.
        /// </summary>
        private void ApplyDrawOrder()
        {
            if (TryResolveBehindBox(out RectTransform parent, out Transform boxBranch) && _rect.parent == parent)
            {
                int target = boxBranch.GetSiblingIndex();
                int current = _rect.GetSiblingIndex();
                if (current == target - 1)
                    return;
                // SetSiblingIndex removes first, so moving down from above shifts the target by one.
                if (current < target)
                    target--;
                _rect.SetSiblingIndex(target);
                return;
            }

            _rect.SetAsLastSibling();
        }

        private static int HeightPercent()
        {
            int pct = MirrorOptions.PlayerPortraitHeightPercent != null
                ? MirrorOptions.PlayerPortraitHeightPercent.Value
                : DefaultHeightPercent;
            return Mathf.Clamp(pct, 20, 70);
        }

        /// <summary>True when the screen, UI scale or config changed since the last layout.</summary>
        private bool LayoutInputsChanged()
        {
            if (_rect == null)
                return false;

            Vector3 scale = _rect.parent != null ? _rect.parent.lossyScale : Vector3.one;
            return Screen.width != _laidOutScreenW
                   || Screen.height != _laidOutScreenH
                   || HeightPercent() != _laidOutHeightPercent
                   || (scale - _laidOutParentScale).sqrMagnitude > 1e-8f;
        }

        /// <summary>Screen pixels per local unit of <paramref name="space"/> along X (1 when unknown).</summary>
        private static float CanvasUnitsToPixels(RectTransform space, Camera eventCam)
        {
            if (space == null)
                return 1f;

            Vector2 a = RectTransformUtility.WorldToScreenPoint(eventCam, space.TransformPoint(Vector3.zero));
            Vector2 b = RectTransformUtility.WorldToScreenPoint(eventCam, space.TransformPoint(new Vector3(100f, 0f, 0f)));
            float perUnit = Mathf.Abs(b.x - a.x) / 100f;
            return perUnit > 0.0001f ? perUnit : 1f;
        }

        /// <summary>
        /// On-screen size in pixels: a fixed share of the screen height (config), width from the
        /// gallery sprite aspect, shrunk if that would exceed <see cref="MaxWidthFraction"/> of the
        /// screen width. Independent of the NPC so it is the same for every conversation.
        /// Full-body PNGs must not use SetNativeSize (huge pixels → screen crop).
        /// </summary>
        private Vector2 ResolvePlayerSizePixels()
        {
            float height = Screen.height * (HeightPercent() / 100f);

            float aspect = FallbackAspect;
            if (_image != null && _image.sprite != null)
            {
                Rect sr = _image.sprite.rect;
                if (sr.height > 0.01f)
                    aspect = sr.width / sr.height;
            }

            float width = height * aspect;
            float maxWidth = Screen.width * MaxWidthFraction;
            if (width > maxWidth && aspect > 0.0001f)
            {
                width = maxWidth;
                height = width / aspect;
            }

            return new Vector2(width, height);
        }

        /// <summary>True when the vanilla NPC bust is on screen with a sprite and a real size.</summary>
        private bool IsNpcBustShowing()
        {
            if (_npcBust == null || !_npcBust.isActiveAndEnabled || _npcBust.sprite == null)
                return false;

            Rect r = _npcBust.rectTransform.rect;
            return Mathf.Abs(r.width) > 1f && Mathf.Abs(r.height) > 1f;
        }

        /// <summary>
        /// Called every frame while the player bust is visible. Hides it once the NPC bust has been
        /// gone for <see cref="HideCheckDelay"/>, even when the UI closed without CancelDialogue.
        /// </summary>
        private void TickVisibleWatch(ref float npcGoneSince)
        {
            if (_relayoutRoutine != null || _npcBust == null || IsNpcBustShowing())
            {
                npcGoneSince = -1f;
                return;
            }

            if (npcGoneSince < 0f)
            {
                npcGoneSince = Time.unscaledTime;
                return;
            }

            if (Time.unscaledTime - npcGoneSince >= HideCheckDelay)
            {
                npcGoneSince = -1f;
                Plugin.Log?.LogDebug("[Dialogue] NPC portrait closed — hiding player bust.");
                Hide();
            }
        }

        private void SuppressIfStale()
        {
            if (_image != null && _relayoutRoutine == null && !IsNpcBustShowing())
                _image.enabled = false;
        }

        private void RelayoutIfInputsChanged()
        {
            if (_relayoutRoutine != null || _image == null || !_image.gameObject.activeSelf)
                return;
            if (LayoutInputsChanged())
                PlaceOnLeftHalf();
        }

        /// <summary>
        /// Lives on the player bust GameObject so it ticks exactly while the bust is visible,
        /// even if the DialogueController host is inactive.
        /// </summary>
        private sealed class BustVisibilityWatch : MonoBehaviour
        {
            public PlayerBustHud Hud;
            private float _npcGoneSince = -1f;

            private void OnEnable()
            {
                _npcGoneSince = -1f;
                // Under the dialogue UI this object goes inactive with it, so a close that skips
                // CancelDialogue leaves it activeSelf. If the UI comes back without Present and
                // without an NPC portrait, do not flash the stale bust; Update hides it (AZR-740).
                if (Hud != null)
                    Hud.SuppressIfStale();
            }

            private void Update()
            {
                if (Hud == null)
                {
                    gameObject.SetActive(false);
                    return;
                }

                Hud.TickVisibleWatch(ref _npcGoneSince);
                Hud.RelayoutIfInputsChanged();
            }
        }

        public void Hide()
        {
            CancelPendingHide();
            if (_relayoutRoutine != null)
            {
                StopCoroutine(_relayoutRoutine);
                _relayoutRoutine = null;
            }

            if (_image != null)
                _image.gameObject.SetActive(false);
        }

        /// <summary>
        /// Vanilla hides the NPC bust in a short delayed call that the next PushDialogue
        /// kills, so the bust survives option-to-node transitions. Follow that outcome.
        /// </summary>
        public void HideWhenNpcBustCloses()
        {
            if (!isActiveAndEnabled)
            {
                Hide();
                return;
            }

            CancelPendingHide();
            _hideRoutine = StartCoroutine(HideIfNpcBustClosed());
        }

        private IEnumerator HideIfNpcBustClosed()
        {
            yield return new WaitForSecondsRealtime(HideCheckDelay);
            _hideRoutine = null;
            if (_npcBust == null || !_npcBust.gameObject.activeInHierarchy)
                Hide();
        }

        private void CancelPendingHide()
        {
            if (_hideRoutine == null)
                return;

            StopCoroutine(_hideRoutine);
            _hideRoutine = null;
        }

        /// <summary>
        /// Show the player's gallery bust. Vanilla <c>isRefreshBust</c> is intentionally ignored —
        /// NPCAI.Interact always passes true (NPC bust flicker during addressable load).
        /// </summary>
        public void Present(bool vows, bool shore, bool costume)
        {
            if (MirrorOptions.Enabled == null || !MirrorOptions.Enabled.Value)
            {
                Hide();
                return;
            }

            CancelPendingHide();
            EnsureVisual();
            if (!_ready || _image == null)
            {
                Plugin.Log?.LogWarning("[Dialogue] Present: PlayerBustHud image not ready.");
                return;
            }

            Plugin.EnsureGalleryCurrent();
            var shelf = Plugin.Shelf;
            if (shelf == null || !shelf.HasAny)
            {
                Plugin.Log?.LogDebug("[Dialogue] Present: shelf empty — hiding.");
                Hide();
                return;
            }

            LookSlot slot = ForcedLookResolver.ResolveActiveLook(vows, shore, costume);
            Sprite sprite = shelf.Get(slot);
            if (sprite == null)
            {
                Plugin.Log?.LogWarning($"[Dialogue] Present: no sprite for look '{slot}'.");
                Hide();
                return;
            }

            _image.sprite = sprite;
            _image.type = Image.Type.Simple;
            _image.preserveAspect = true;
            _image.color = Color.white;
            // Do not SetNativeSize — gallery PNGs are full-body at large pixel sizes and
            // would overflow the screen. Size is set in PlaceOnLeftHalf from NPC height.
            // Stay hidden until final left placement so we never flash on the NPC side.
            _image.gameObject.SetActive(false);

            if (_relayoutRoutine != null)
                StopCoroutine(_relayoutRoutine);
            _relayoutRoutine = StartCoroutine(PresentAfterNpcSettles(slot, shelf.LoadedFrom));
        }

        private IEnumerator PresentAfterNpcSettles(LookSlot slot, string loadedFrom)
        {
            // Wait for vanilla LoadBust + ActivateBustsNextFrame (size/active). Usually a few frames;
            // a cold addressable load can take longer, so keep waiting (up to NpcWaitSeconds) while
            // the NPC bust is still hidden instead of giving up and showing the player alone.
            float deadline = Time.unscaledTime + NpcWaitSeconds;
            for (int i = 0; ; i++)
            {
                yield return null;
                if (_npcBust == null)
                {
                    if (i >= 45)
                        break;
                    continue;
                }

                if (IsNpcBustShowing() && (_npcBust.rectTransform.sizeDelta.x > 1f || i >= 45))
                    break;
                if (Time.unscaledTime >= deadline)
                    break;
            }

            // One more frame so NPC size/offset stick before we sample size + Y.
            yield return null;

            // Museum donations and similar popups run the bust setter without showing an NPC
            // portrait. With nothing to line up with (and nothing whose close would hide us),
            // the player bust used to appear oversized at the bottom and stay up. Stay hidden.
            if (_npcBust != null && !IsNpcBustShowing())
            {
                Plugin.Log?.LogDebug("[Dialogue] No NPC portrait on screen — player bust stays hidden.");
                _relayoutRoutine = null;
                yield break;
            }

            PlaceOnLeftHalf();
            if (_image != null)
            {
                _image.enabled = true;
                _image.gameObject.SetActive(true);
            }

            if (!_loggedLayout && _rect != null)
            {
                _loggedLayout = true;
                string parentName = _rect.parent != null ? _rect.parent.name : "(null)";
                string npcParent = _npcBust != null && _npcBust.rectTransform.parent != null
                    ? _npcBust.rectTransform.parent.name
                    : "(null)";
                Vector2 npcPos = _npcBust != null
                    ? _npcBust.rectTransform.anchoredPosition
                    : Vector2.zero;
                float npcH = 0f;
                if (_npcBust != null)
                {
                    npcH = Mathf.Abs(_npcBust.rectTransform.rect.height);
                    if (npcH <= 1f)
                        npcH = Mathf.Abs(_npcBust.rectTransform.sizeDelta.y);
                }

                Vector2 spritePx = Vector2.zero;
                if (_image != null && _image.sprite != null)
                {
                    Rect sr = _image.sprite.rect;
                    spritePx = new Vector2(sr.width, sr.height);
                }

                Vector3 playerScreen = RectTransformUtility.WorldToScreenPoint(null, _rect.position);
                Plugin.Log?.LogDebug(
                    $"[Dialogue] Player bust layout: parent='{parentName}' anchoredPosition={_rect.anchoredPosition} " +
                    $"sizeDelta={_rect.sizeDelta} spritePx={spritePx} npcHeight={npcH} " +
                    $"anchors=({_rect.anchorMin},{_rect.anchorMax}) " +
                    $"screen={playerScreen} npcParent='{npcParent}' npcAnchored={npcPos} " +
                    $"siblingIndex={_rect.GetSiblingIndex()}");
            }

            Plugin.Log?.LogDebug($"[Dialogue] Present player bust '{slot}' from '{loadedFrom}'.");
            _relayoutRoutine = null;
        }
    }
}
