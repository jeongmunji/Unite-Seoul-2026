using UnityEngine;
using UnityEngine.UI;

namespace LoadyDungeons.Profiling
{
    /// <summary>
    /// Hooks the Main Menu "Record" button to the persistent
    /// <see cref="ProfilerRecorderService"/>. Wire the Button's onClick to
    /// <see cref="Toggle"/>. Optionally assign the button's label so it reflects
    /// the current recording state.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ProfilerRecordButton : MonoBehaviour
    {
        [Tooltip("Optional: the button's label. When set, text switches between Idle/Recording states.")]
        [SerializeField] private Text label;
        [SerializeField] private string idleText = "Record";
        [SerializeField] private string recordingText = "Stop";

        private bool _lastState;

        public void Toggle()
        {
            ProfilerRecorderService.GetOrCreate().ToggleRecording();
            RefreshLabel(force: true);
        }

        private void Update()
        {
            var service = ProfilerRecorderService.Instance;
            bool recording = service != null && service.IsRecording;
            if (recording != _lastState)
                RefreshLabel(force: true, recordingOverride: recording);
        }

        private void RefreshLabel(bool force, bool? recordingOverride = null)
        {
            if (label == null)
                return;

            var service = ProfilerRecorderService.Instance;
            bool recording = recordingOverride ?? (service != null && service.IsRecording);
            _lastState = recording;

            string desired = recording ? recordingText : idleText;
            if (force || label.text != desired)
                label.text = desired;
        }
    }
}