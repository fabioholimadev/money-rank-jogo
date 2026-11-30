using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MoneyRank.V4.Presentation
{
    /// <summary>
    /// Behaviour shared by every screen: notices (toast and banner) on their own layer, keyboard focus, Esc, input
    /// blocking behind windows and rebuilding when the canvas changes size. Presentation only.
    /// </summary>
    public sealed partial class V4Hud
    {
        private RectTransform _overlayRoot;
        private Image _toastPlate, _bannerPlate;
        private Text _banner;
        private float _bannerUntil;
        private bool _modalOpen, _panelOpen, _endOpen;

        private void InitOverlay()
        {
            _overlayRoot = V4Ui.Rect(_canvas.transform, "Overlay", UiAnchor.Stretch, 0, 0, 0, 0);
            _toastPlate = V4Ui.Card(_overlayRoot, "ToastPlate", V4Ui.Panel, UiAnchor.BC, 0, 228, 1100, 48, 10);
            _toastPlate.raycastTarget = false;
            var edge = _toastPlate.gameObject.AddComponent<Outline>(); edge.effectColor = V4Ui.Border; edge.effectDistance = new Vector2(2f, -2f);
            _toast = V4Ui.Label(_toastPlate.transform, string.Empty, 22, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.Stretch, 14, 2, 14, 2, FontStyle.Bold);
            _toast.verticalOverflow = VerticalWrapMode.Overflow;
            _bannerPlate = V4Ui.Card(_overlayRoot, "BannerPlate", V4Ui.Panel, UiAnchor.TC, 0, 96, 1000, 120);
            _bannerPlate.raycastTarget = false;
            _banner = V4Ui.Label(_bannerPlate.transform, string.Empty, 48, Color.white, TextAnchor.MiddleCenter, UiAnchor.Stretch, 20, 4, 20, 4, FontStyle.Bold);
            _banner.verticalOverflow = VerticalWrapMode.Overflow;
            ClearNotices();
        }

        private void ClearNotices()
        {
            if (_toast == null) return;
            _toast.text = string.Empty;
            _toastPlate.gameObject.SetActive(false);
            _bannerPlate.gameObject.SetActive(false);
        }

        private void Toast(string text) => ShowToast(text, V4Ui.Gold);

        private void ToastError(string text) => ShowToast(string.IsNullOrEmpty(text) ? text : "Erro: " + text, V4Ui.Bad);

        private void ShowToast(string text, Color color)
        {
            if (_toast == null) return;
            _toast.text = text ?? string.Empty;
            _toast.color = color;
            PlaceNotices();
        }

        /// <summary>The plate follows the text and moves below an open window so it never covers its content.</summary>
        private void PlaceNotices()
        {
            if (_toast == null) return;
            PlaceBanner();
            var visible = _toast.text.Length > 0 && _matchRoot.gameObject.activeSelf;
            _toastPlate.gameObject.SetActive(visible);
            if (!visible) return;
            var rt = _toastPlate.rectTransform;
            var window = _modalOpen || _panelOpen || _endOpen;
            var limit = window ? 1500f : 1100f;
            rt.sizeDelta = new Vector2(limit, 48f);
            var width = Mathf.Min(limit, _toast.preferredWidth + 56f);
            rt.sizeDelta = new Vector2(width, 48f);
            var height = Mathf.Max(window ? 36f : 48f, _toast.preferredHeight + 10f);
            rt.sizeDelta = new Vector2(width, height);
            // Under a window there is a free strip at the bottom (the windows end 56 units or more above the edge).
            rt.anchoredPosition = new Vector2(0f, window ? 8f : 228f);
        }

        private void ShowBanner(string text, float seconds = 2.6f)
        {
            if (_banner == null) return;
            _banner.text = text;
            _bannerUntil = Time.unscaledTime + seconds;
            _bannerPlate.gameObject.SetActive(true);
            PlaceBanner();
        }

        /// <summary>With a window open the banner is hidden (the toast already reports the result), so it covers nothing;
        /// it shows again if the window closes before its time ends.</summary>
        private void PlaceBanner()
        {
            if (_bannerPlate == null || !_bannerPlate.gameObject.activeSelf) return;
            var group = _bannerPlate.GetComponent<CanvasGroup>();
            if (group == null) group = _bannerPlate.gameObject.AddComponent<CanvasGroup>();
            group.alpha = _modalOpen || _panelOpen || _endOpen ? 0f : 1f;
            _banner.fontSize = 48;
            var rt = _bannerPlate.rectTransform;
            rt.sizeDelta = new Vector2(1300f, 120f);
            var width = Mathf.Min(1300f, _banner.preferredWidth + 80f);
            rt.sizeDelta = new Vector2(width, 120f);
            rt.sizeDelta = new Vector2(width, _banner.preferredHeight + 32f);
            rt.anchoredPosition = new Vector2(0f, -96f);
        }

        private void UpdateNotices()
        {
            if (_bannerPlate != null && _bannerPlate.gameObject.activeSelf && Time.unscaledTime > _bannerUntil) _bannerPlate.gameObject.SetActive(false);
            if (_toastPlate != null && _toastPlate.gameObject.activeSelf && !_matchRoot.gameObject.activeSelf) ClearNotices();
        }

        // ------------------------------------------------------------------ blocking behind windows

        private static void SetBlocked(RectTransform root, bool blocked)
        {
            if (root == null) return;
            var group = root.GetComponent<CanvasGroup>();
            if (group == null) group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = !blocked;
        }

        private void ApplyBlocking()
        {
            var covered = _modalOpen || _endOpen;
            SetBlocked(_matchRoot, covered);
            SetBlocked(_cardsRoot, _panelOpen);
            SetBlocked(_sideRoot, _panelOpen);
            SetBlocked(_controlRoot, _panelOpen);
            SetBlocked(_panelRoot, covered);
            SetBlocked(_modalRoot, _endOpen);
        }

        // ------------------------------------------------------------------ resize

        private Vector2 _canvasSize;
        private float _canvasScale;

        private void RememberCanvasSize()
        {
            _canvasSize = ((RectTransform)_canvas.transform).rect.size;
        }

        /// <summary>Column layouts depend on the canvas height; text meshes are regenerated when the scale changes.</summary>
        private void RefreshOnResize()
        {
            if (_canvas == null) return;
            if (!Mathf.Approximately(_canvasScale, _canvas.scaleFactor))
            {
                _canvasScale = _canvas.scaleFactor;
                foreach (var text in _canvas.GetComponentsInChildren<Text>()) text.SetAllDirty();
            }
            if (_session == null || !_matchRoot.gameObject.activeSelf) return;
            var size = ((RectTransform)_canvas.transform).rect.size;
            if ((size - _canvasSize).sqrMagnitude > 1f) Refresh();
        }

        // ------------------------------------------------------------------ keyboard

        private readonly List<Button> _focusTargets = new List<Button>();
        private string _focusPath;

        /// <summary>Registers the primary action of a screen or window; later registrations are on upper layers.</summary>
        private void FocusTarget(Button button)
        {
            _focusTargets.RemoveAll(b => b == null);
            _focusTargets.Add(button);
        }

        private void ResetFocusTargets() => _focusTargets.Clear();

        private string PathOf(Transform t)
        {
            var path = t.name;
            for (var p = t.parent; p != null && p != _canvas.transform; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        /// <summary>Keeps something selected: the same control after a rebuild, otherwise the primary action on top.</summary>
        private void LateUpdate()
        {
            var events = EventSystem.current;
            if (events == null || _canvas == null || events.alreadySelecting) return;
            var selected = events.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy)
            {
                var current = selected.GetComponent<Selectable>();
                if (current != null && current.IsInteractable() && selected.transform.IsChildOf(_canvas.transform)) { _focusPath = PathOf(selected.transform); return; }
            }
            if (_focusPath != null)
                foreach (var candidate in _canvas.GetComponentsInChildren<Button>())
                    if (candidate.IsInteractable() && PathOf(candidate.transform) == _focusPath) { events.SetSelectedGameObject(candidate.gameObject); return; }
            for (var i = _focusTargets.Count - 1; i >= 0; i--)
            {
                var target = _focusTargets[i];
                if (target == null || !target.gameObject.activeInHierarchy || !target.IsInteractable()) continue;
                events.SetSelectedGameObject(target.gameObject);
                return;
            }
        }

        /// <summary>Esc closes the open panel or minimises the decision; it never confirms. Page keys scroll the top list.</summary>
        private void HandleKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || _session == null || !_matchRoot.gameObject.activeSelf) { ScrollWithKeys(keyboard); return; }
            if (keyboard.escapeKey.wasPressedThisFrame && !_endOpen)
            {
                if (_modalOpen) { _modalDismissed = true; Refresh(); }
                else if (_panelOpen) { _panel = SidePanel.None; Refresh(); }
            }
            ScrollWithKeys(keyboard);
        }

        private void ScrollWithKeys(Keyboard keyboard)
        {
            if (keyboard == null) return;
            var direction = keyboard.pageUpKey.wasPressedThisFrame ? 1f : keyboard.pageDownKey.wasPressedThisFrame ? -1f : 0f;
            if (direction == 0f) return;
            foreach (var scroll in _canvas.GetComponentsInChildren<ScrollRect>())
            {
                var hidden = scroll.content.rect.height - scroll.viewport.rect.height;
                if (hidden <= 1f) continue;
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + direction * scroll.viewport.rect.height * 0.8f / hidden);
            }
        }
    }
}
