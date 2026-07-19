using UnityEngine;
using UnityEngine.UI;

namespace LoadyDungeons.RecordPlayback
{
    /// <summary>
    /// Button hook for the input record/replay feature. Bind a Button's onClick to
    /// <see cref="Toggle"/> to start/stop recording, or to <see cref="Replay"/> to
    /// play back the most recent recording. Ensures a persistent
    /// <see cref="RecordPlayService"/> exists.
    ///
    /// This can live on any GameObject (e.g. a shared controller); buttons simply
    /// wire their onClick to <see cref="Toggle"/> / <see cref="Replay"/> on it.
    /// </summary>
    public class RecordPlay : MonoBehaviour
    {
        [Tooltip("Optional: the button's label. When set, text switches between Idle/Recording states.")]
        [SerializeField] private Text label;
        [SerializeField] private string idleText = "Record";
        [SerializeField] private string recordingText = "Stop";

        private bool _lastState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SetupFrameRate()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SetupDebugLogger()
        {
            #if ENABLE_LOG || UNITY_EDITOR
                Debug.unityLogger.logEnabled = true;
            #else
                Debug.unityLogger.logEnabled = false;
            #endif
        }

        /// <summary>Start/stop input recording.</summary>
        public void Toggle()
        {
            RecordPlayService.GetOrCreate().ToggleRecording();
            RefreshLabel(force: true);
        }

        /// <summary>Replay the latest recording, jumping into gameplay so there is a player to drive.</summary>
        public void Replay()
        {
            var service = RecordPlayService.GetOrCreate();

            if (service.IsRecording)
                service.StopRecording(true);

            if (service.StartReplay())
                GameManager.LoadNextLevel();
            else
                Debug.LogWarning("[RecordPlay] No recording found to replay.");
        }

        private void Update()
        {
            if (label == null)
                return;

            var service = RecordPlayService.Instance;
            bool recording = service != null && service.IsRecording;
            if (recording != _lastState)
                RefreshLabel(force: true, recordingOverride: recording);
        }

        private void RefreshLabel(bool force, bool? recordingOverride = null)
        {
            if (label == null)
                return;

            var service = RecordPlayService.Instance;
            bool recording = recordingOverride ?? (service != null && service.IsRecording);
            _lastState = recording;

            string desired = recording ? recordingText : idleText;
            if (force || label.text != desired)
                label.text = desired;
        }
    }
}