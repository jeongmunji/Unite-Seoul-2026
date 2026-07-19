using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoadyDungeons.RecordPlayback
{
    /// <summary>
    /// Keeps a Button interactable only while at least one saved input recording
    /// exists (see <see cref="RecordPlayService.HasAnyRecording"/>). When none is
    /// available the button is disabled, so it grays out and blocks clicks.
    ///
    /// Availability is re-evaluated on discrete events rather than every frame:
    /// when this object is enabled, whenever a scene finishes loading, and whenever
    /// something calls <see cref="RequestRefresh"/> (e.g. the Options popup closing
    /// after a recording was saved).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ReplayButtonAvailability : MonoBehaviour
    {
        /// <summary>
        /// Raised to ask every live availability component to re-check the disk.
        /// Call <see cref="RequestRefresh"/> to invoke it.
        /// </summary>
        public static event Action RefreshRequested;

        /// <summary>Ask all active availability components to re-evaluate now.</summary>
        public static void RequestRefresh() => RefreshRequested?.Invoke();

        [Tooltip("Tint applied to the button graphic while no recording is available.")]
        [SerializeField] private Color unavailableTint = new Color(0.55f, 0.55f, 0.55f, 0.5f);

        private Button _button;
        private Graphic _targetGraphic;
        private Color _availableColor = Color.white;
        private bool _cachedColor;
        private bool _lastAvailable;
        private bool _hasState;

        private void Awake()
        {
            _button = GetComponent<Button>();
            // Prefer the button's own target graphic; fall back to any Image on this object.
            _targetGraphic = _button != null && _button.targetGraphic != null
                ? _button.targetGraphic
                : GetComponent<Graphic>();

            if (_targetGraphic != null)
            {
                _availableColor = _targetGraphic.color;
                _cachedColor = true;
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshRequested += Refresh;

            _hasState = false; // force an apply on (re)enable
            Refresh();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RefreshRequested -= Refresh;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Refresh();

        private void Refresh()
        {
            bool available = RecordPlayService.HasAnyRecording();
            if (_hasState && available == _lastAvailable)
                return;

            _lastAvailable = available;
            _hasState = true;

            if (_button != null)
                _button.interactable = available;

            // Gray the graphic out ourselves so the disabled look works even with a
            // SpriteSwap transition (which does not tint on disable).
            if (_targetGraphic != null && _cachedColor)
                _targetGraphic.color = available ? _availableColor : unavailableTint;
        }
    }
}
