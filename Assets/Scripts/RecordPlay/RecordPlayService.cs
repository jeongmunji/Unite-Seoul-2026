using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LoadyDungeons.RecordPlayback
{
    /// <summary>One captured input sample. Only public fields are serialized by JsonUtility.</summary>
    [Serializable]
    public class InputSample
    {
        public float t;       // seconds since the first recorded gameplay frame
        public int level;     // GameManager.s_CurrentLevel at capture time
        public bool pressed;  // mouse button / touch held this frame
        public float x;       // screen X
        public float y;       // screen Y
    }

    /// <summary>Serializable container written to / read from disk as JSON.</summary>
    [Serializable]
    public class InputRecording
    {
        public string sessionId;
        public string startTimeUtc;
        public string endTimeUtc;
        public string unityVersion;
        public string platform;
        public int sampleCount;
        public InputSample[] samples;
    }

    /// <summary>
    /// Persistent (DontDestroyOnLoad) singleton that records the player's raw input
    /// (pressed + screen position) once per gameplay frame and can replay it later.
    /// Recording spans scene loads and stops automatically when the game quits or the
    /// Main Menu is (re)loaded.
    ///
    /// Input is pushed in by <see cref="PlayerController"/> so only real gameplay frames
    /// are captured. Replay is time-based ("close enough"): samples are fed back by
    /// elapsed time, letting normal physics/game logic reproduce the run.
    /// </summary>
    public class RecordPlayService : MonoBehaviour
    {
        public static RecordPlayService Instance { get; private set; }

        [Tooltip("Safety cap. Recording auto-stops and saves once this many samples are captured.")]
        [SerializeField] private int maxSamples = 108000; // ~30 min at 60 fps

        [Tooltip("Scene name that ends an active recording when loaded.")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        public bool IsRecording { get; private set; }
        public bool IsReplaying { get; private set; }
        public int SampleCount => _samples != null ? _samples.Count : 0;
        public string LastSavedPath { get; private set; }
        public string LastLoadedPath { get; private set; }

        // Recording state
        private List<InputSample> _samples;
        private bool _recordStarted;
        private float _recordStartUnscaled;
        private DateTime _recordStartUtc;
        private string _sessionId;

        // Replay state
        private InputSample[] _replaySamples;
        private int _replayIndex;
        private bool _replayStarted;
        private float _replayStartUnscaled;
        private float _lastSampleTime;
        private InputSample _currentReplay;

        public static RecordPlayService GetOrCreate()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("RecordPlayService");
            return go.AddComponent<RecordPlayService>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // ---------------------------------------------------------------- Recording

        public void ToggleRecording()
        {
            if (IsRecording)
                StopRecording(true);
            else
                StartRecording();
        }

        public void StartRecording()
        {
            if (IsRecording)
                return;

            // Recording and replaying are mutually exclusive.
            if (IsReplaying)
                StopReplay();

            _samples = new List<InputSample>(4096);
            _recordStarted = false;
            _recordStartUtc = DateTime.UtcNow;
            _sessionId = _recordStartUtc.ToString("yyyyMMdd_HHmmss");
            IsRecording = true;

            Debug.Log("[RecordPlay] Input recording started.");
        }

        /// <summary>Called by <see cref="PlayerController"/> each gameplay frame while recording.</summary>
        public void RecordFrame(bool pressed, Vector2 screenPos)
        {
            if (!IsRecording)
                return;

            if (!_recordStarted)
            {
                _recordStartUnscaled = Time.unscaledTime;
                _recordStarted = true;
            }

            _samples.Add(new InputSample
            {
                t = Time.unscaledTime - _recordStartUnscaled,
                level = GameManager.s_CurrentLevel,
                pressed = pressed,
                x = screenPos.x,
                y = screenPos.y,
            });

            if (_samples.Count >= maxSamples)
            {
                Debug.Log("[RecordPlay] Max samples reached (" + maxSamples + "). Stopping.");
                StopRecording(true);
            }
        }

        public void StopRecording(bool save)
        {
            if (!IsRecording)
                return;

            IsRecording = false;

            if (save && _samples != null && _samples.Count > 0)
                SaveToJson();
            else if (save)
                Debug.Log("[RecordPlay] Recording stopped with no samples; nothing saved.");
        }

        private void SaveToJson()
        {
            var recording = new InputRecording
            {
                sessionId = _sessionId,
                startTimeUtc = _recordStartUtc.ToString("o"),
                endTimeUtc = DateTime.UtcNow.ToString("o"),
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                sampleCount = _samples.Count,
                samples = _samples.ToArray(),
            };

            string dir = Path.Combine(Application.persistentDataPath, "InputRecordings");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "input_" + _sessionId + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(recording, true));

            LastSavedPath = path;
            Debug.Log("[RecordPlay] Saved " + _samples.Count + " input samples to: " + path);
        }

        // ---------------------------------------------------------------- Replay

        /// <summary>Loads a recording (latest by default) and arms replay. Returns false if none found.</summary>
        public bool StartReplay(string path = null)
        {
            if (IsRecording)
                StopRecording(true);

            if (string.IsNullOrEmpty(path))
                path = GetLatestRecordingPath();

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Debug.LogWarning("[RecordPlay] No recording file found to replay.");
                return false;
            }

            var rec = JsonUtility.FromJson<InputRecording>(File.ReadAllText(path));
            if (rec == null || rec.samples == null || rec.samples.Length == 0)
            {
                Debug.LogWarning("[RecordPlay] Recording at " + path + " has no samples.");
                return false;
            }

            _replaySamples = rec.samples;
            _lastSampleTime = _replaySamples[_replaySamples.Length - 1].t;
            _replayIndex = 0;
            _replayStarted = false;
            _currentReplay = null;
            IsReplaying = true;
            LastLoadedPath = path;

            Debug.Log("[RecordPlay] Replay armed with " + _replaySamples.Length + " samples from: " + path);
            return true;
        }

        /// <summary>Called by <see cref="PlayerController"/> each frame while replaying.</summary>
        public void GetReplayInput(out bool pressed, out Vector2 screenPos)
        {
            pressed = false;
            screenPos = Vector2.zero;

            if (!IsReplaying || _replaySamples == null)
                return;

            // Align the replay clock to the first gameplay frame after arming, so any
            // scene-load delay does not eat the opening inputs.
            if (!_replayStarted)
            {
                _replayStartUnscaled = Time.unscaledTime;
                _replayStarted = true;
            }

            float elapsed = Time.unscaledTime - _replayStartUnscaled;

            while (_replayIndex < _replaySamples.Length && _replaySamples[_replayIndex].t <= elapsed)
            {
                _currentReplay = _replaySamples[_replayIndex];
                _replayIndex++;
            }

            if (_replayIndex >= _replaySamples.Length && elapsed > _lastSampleTime)
            {
                Debug.Log("[RecordPlay] Replay finished.");
                StopReplay();
                return;
            }

            if (_currentReplay != null)
            {
                pressed = _currentReplay.pressed;
                screenPos = new Vector2(_currentReplay.x, _currentReplay.y);
            }
        }

        public void StopReplay()
        {
            IsReplaying = false;
            _replaySamples = null;
            _currentReplay = null;
        }

        /// <summary>True if at least one saved input recording exists on disk.</summary>
        public static bool HasAnyRecording()
        {
            return GetLatestRecordingPath() != null;
        }

        private static string GetLatestRecordingPath()
        {
            string dir = Path.Combine(Application.persistentDataPath, "InputRecordings");
            if (!Directory.Exists(dir))
                return null;

            string[] files = Directory.GetFiles(dir, "input_*.json");
            if (files == null || files.Length == 0)
                return null;

            Array.Sort(files, StringComparer.Ordinal); // timestamped names sort chronologically
            return files[files.Length - 1];
        }

        // ---------------------------------------------------------------- Lifecycle / stop conditions

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Returning to the Main Menu ends an active recording.
            // Note: recording is started while the Main Menu is already loaded, so no
            // sceneLoaded event fires for it at start — this only triggers on a real return.
            if (IsRecording && scene.name == mainMenuSceneName)
            {
                Debug.Log("[RecordPlay] Main Menu loaded; stopping recording.");
                StopRecording(true);
            }
        }

        private void OnApplicationQuit()
        {
            // "Player stops the game" — flush whatever we have.
            if (IsRecording)
                StopRecording(true);
        }

        private void OnDisable()
        {
            if (IsRecording)
                StopRecording(true);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this)
                Instance = null;
        }
    }
}