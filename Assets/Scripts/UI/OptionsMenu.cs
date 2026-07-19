using UnityEngine;
using UnityEngine.UI;
using LoadyDungeons.RecordPlayback;
using LoadyDungeons.Profiling;

namespace LoadyDungeons.UI
{
    /// <summary>
    /// Controls the Main Menu "Options" popup. The popup exposes two toggles:
    /// "Record Play" (drives <see cref="RecordPlayService"/>) and "Record Profile"
    /// (drives <see cref="ProfilerRecorderService"/>).
    ///
    /// Toggle ON starts recording; toggle OFF stops and SAVES the recording.
    /// The toggle visuals are continuously synced to each service's actual state
    /// while the popup is open, so if a service auto-stops (scene change or the
    /// max-samples/frames cap) the UI stays correct.
    ///
    /// Wire the "Options" button's onClick to <see cref="Open"/>, and both the
    /// Close button and the backdrop to <see cref="Close"/>.
    /// </summary>
    public class OptionsMenu : MonoBehaviour
    {
        [Header("Popup")]
        [Tooltip("Root object (backdrop + panel) toggled on/off. Starts hidden.")]
        [SerializeField] private GameObject popupRoot;

        [Header("Toggles")]
        [SerializeField] private Toggle recordPlayToggle;
        [SerializeField] private Toggle recordProfileToggle;

        [Header("Profile Frames")]
        [Tooltip("Slider (1000-4000, whole numbers) that sets the profile recording frame cap.")]
        [SerializeField] private Slider profileFramesSlider;
        [Tooltip("Optional label showing the current profile frame cap.")]
        [SerializeField] private Text profileFramesLabel;

        private void Awake()
        {
            if (recordPlayToggle != null)
                recordPlayToggle.onValueChanged.AddListener(OnRecordPlayChanged);
            if (recordProfileToggle != null)
                recordProfileToggle.onValueChanged.AddListener(OnRecordProfileChanged);
            if (profileFramesSlider != null)
                profileFramesSlider.onValueChanged.AddListener(OnProfileFramesChanged);

            if (popupRoot != null)
                popupRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (recordPlayToggle != null)
                recordPlayToggle.onValueChanged.RemoveListener(OnRecordPlayChanged);
            if (recordProfileToggle != null)
                recordProfileToggle.onValueChanged.RemoveListener(OnRecordProfileChanged);
            if (profileFramesSlider != null)
                profileFramesSlider.onValueChanged.RemoveListener(OnProfileFramesChanged);
        }

        /// <summary>Show the popup, syncing the toggles to current recording state.</summary>
        public void Open()
        {
            SyncToggles();
            SyncProfileFrames();
            if (popupRoot != null)
                popupRoot.SetActive(true);
        }

        /// <summary>Hide the popup. Recording (if any) keeps running in the background.</summary>
        public void Close()
        {
            if (popupRoot != null)
                popupRoot.SetActive(false);

            // A recording may have just been saved (Record Play toggled off), so ask
            // any Replay button to re-evaluate its availability.
            ReplayButtonAvailability.RequestRefresh();
        }

        private void Update()
        {
            // Only worth syncing while visible.
            if (popupRoot != null && popupRoot.activeInHierarchy)
                SyncToggles();
        }

        /// <summary>Reflect each service's live IsRecording state without firing callbacks.</summary>
        private void SyncToggles()
        {
            if (recordPlayToggle != null)
            {
                var svc = RecordPlayService.Instance;
                recordPlayToggle.SetIsOnWithoutNotify(svc != null && svc.IsRecording);
            }

            if (recordProfileToggle != null)
            {
                var svc = ProfilerRecorderService.Instance;
                recordProfileToggle.SetIsOnWithoutNotify(svc != null && svc.IsRecording);
            }
        }

        private void OnRecordPlayChanged(bool isOn)
        {
            var svc = RecordPlayService.GetOrCreate();
            if (isOn)
                svc.StartRecording();
            else
                svc.StopRecording(true); // stop and save
        }

        private void OnRecordProfileChanged(bool isOn)
        {
            var svc = ProfilerRecorderService.GetOrCreate();
            if (isOn)
            {
                // Apply the chosen frame cap before recording begins.
                if (profileFramesSlider != null)
                    svc.MaxFrames = Mathf.RoundToInt(profileFramesSlider.value);
                svc.StartRecording();
            }
            else
            {
                svc.StopRecording(true); // stop and save
            }
        }

        private void OnProfileFramesChanged(float value)
        {
            int frames = Mathf.RoundToInt(value);
            UpdateProfileFramesLabel(frames);

            // If a recording is already running, update its cap live.
            var svc = ProfilerRecorderService.Instance;
            if (svc != null)
                svc.MaxFrames = frames;
        }

        /// <summary>Reflect the current/target frame cap on the slider and label.</summary>
        private void SyncProfileFrames()
        {
            if (profileFramesSlider == null)
                return;

            var svc = ProfilerRecorderService.Instance;
            if (svc != null)
            {
                float clamped = Mathf.Clamp(svc.MaxFrames, profileFramesSlider.minValue, profileFramesSlider.maxValue);
                profileFramesSlider.SetValueWithoutNotify(clamped);
            }

            UpdateProfileFramesLabel(Mathf.RoundToInt(profileFramesSlider.value));
        }

        private void UpdateProfileFramesLabel(int frames)
        {
            if (profileFramesLabel != null)
                profileFramesLabel.text = "Frames Count : " + frames;
        }

        /// <summary>
        /// Deletes all saved binary profile captures (*.data) to free space, leaving the
        /// JSON counter files. Wire a button's onClick to this.
        /// </summary>
        public void ClearProfileData()
        {
            int deleted = ProfilerRecorderService.ClearDataFiles();
            Debug.Log($"[OptionsMenu] Cleared {deleted} profile .data file(s).");
        }
    }
}
