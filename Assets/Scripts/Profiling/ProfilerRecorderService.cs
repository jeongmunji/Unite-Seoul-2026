using System;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace LoadyDungeons.Profiling
{
    /// <summary>
    /// One row of captured profiling data for a single frame.
    /// Only public fields are serialized by JsonUtility.
    /// A value of -1 means the underlying counter was not available on this platform/frame.
    /// </summary>
    [Serializable]
    public class FrameSample
    {
        public int frame;                 // Time.frameCount
        public float frameTimeMs;         // total frame time (unscaled)
        public float fps;                 // derived from frame time
        public float mainThreadMs;        // CPU main thread time
        public float renderThreadMs;      // CPU render thread time
        public long gcAllocatedBytes;     // managed allocations this frame
        public long totalUsedMemoryBytes; // total used memory
        public long gcUsedMemoryBytes;    // managed heap used
        public int drawCalls;
        public int batches;
        public int setPassCalls;
        public long triangles;
        public long vertices;
    }

    /// <summary>Serializable container written to disk as JSON.</summary>
    [Serializable]
    public class ProfileRecording
    {
        public string sessionId;
        public string startTimeUtc;
        public string endTimeUtc;
        public string unityVersion;
        public string platform;
        public int maxFrames;
        public int frameCount;
        public FrameSample[] frames;
    }

    /// <summary>
    /// Persistent (DontDestroyOnLoad) service that records Unity Profiler counters
    /// once per frame while active, and writes the result to JSON in
    /// Application.persistentDataPath. Recording spans scene loads and stops
    /// automatically once <see cref="MaxFrames"/> frames have been captured.
    /// </summary>
    public class ProfilerRecorderService : MonoBehaviour
    {
        public static ProfilerRecorderService Instance { get; private set; }

        [Tooltip("Recording stops and saves automatically once this many frames are captured.")]
        [SerializeField] private int maxFrames = 2000;

        [Tooltip("Also stream a full binary profiler capture (.raw) alongside the JSON counters. " +
                 "Editor / Development builds only. Note: this adds overhead that inflates the " +
                 "recorded counter values, so the JSON numbers are no longer a clean baseline.")]
        [SerializeField] private bool captureBinaryLog = true;

        // True while a binary profiler log is actively streaming to disk.
        private bool _binaryLogActive;
        // Path passed to Profiler.logFile (no extension); used to rename the output afterwards.
        private string _binaryLogBasePath;

        public int MaxFrames
        {
            get => maxFrames;
            set => maxFrames = Mathf.Max(1, value);
        }

        public bool IsRecording { get; private set; }
        public int FrameCount => _frames != null ? _frames.Count : 0;
        public string LastSavedPath { get; private set; }

        // Profiler recorders (structs).
        private ProfilerRecorder _mainThread;   // nanoseconds
        private ProfilerRecorder _renderThread; // nanoseconds
        private ProfilerRecorder _gcAlloc;      // bytes
        private ProfilerRecorder _totalUsedMem; // bytes
        private ProfilerRecorder _gcUsedMem;    // bytes
        // Unity 6 does not expose aggregate "Draw Calls Count"/"Batches Count" via
        // ProfilerRecorder, so we sum the per-category breakdown counters instead.
        private ProfilerRecorder _drawCallsDynamic;
        private ProfilerRecorder _drawCallsStatic;
        private ProfilerRecorder _drawCallsInstanced;
        private ProfilerRecorder _batchesDynamic;
        private ProfilerRecorder _batchesStatic;
        private ProfilerRecorder _batchesInstanced;
        private ProfilerRecorder _setPassCalls;
        private ProfilerRecorder _triangles;
        private ProfilerRecorder _vertices;

        private List<FrameSample> _frames;
        private DateTime _startUtc;
        private string _sessionId;

        /// <summary>Returns the singleton, creating a persistent instance if needed.</summary>
        public static ProfilerRecorderService GetOrCreate()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("ProfilerRecorderService");
            return go.AddComponent<ProfilerRecorderService>();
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
        }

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

            _frames = new List<FrameSample>(Mathf.Min(maxFrames, 8192));
            _startUtc = DateTime.UtcNow;
            _sessionId = _startUtc.ToString("yyyyMMdd_HHmmss");

            StartBinaryLog();

            _mainThread   = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
            _renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Render, "CPU Render Thread Frame Time");
            _gcAlloc      = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _totalUsedMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _gcUsedMem    = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _drawCallsDynamic   = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Dynamic Batched Draw Calls Count");
            _drawCallsStatic    = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Static Batched Draw Calls Count");
            _drawCallsInstanced = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Instanced Batched Draw Calls Count");
            _batchesDynamic     = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Dynamic Batches Count");
            _batchesStatic      = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Static Batches Count");
            _batchesInstanced   = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Instanced Batches Count");
            _setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles    = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _vertices     = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");

            IsRecording = true;
            Debug.Log($"[ProfilerRecorder] Recording started (maxFrames={maxFrames}).");
        }

        private void LateUpdate()
        {
            if (!IsRecording)
                return;

            float dt = Time.unscaledDeltaTime;
            var sample = new FrameSample
            {
                frame = Time.frameCount,
                frameTimeMs = dt * 1000f,
                fps = dt > 0f ? 1f / dt : 0f,
                mainThreadMs = _mainThread.Valid ? _mainThread.LastValue / 1e6f : -1f,
                renderThreadMs = _renderThread.Valid ? _renderThread.LastValue / 1e6f : -1f,
                gcAllocatedBytes = _gcAlloc.Valid ? _gcAlloc.LastValue : -1,
                totalUsedMemoryBytes = _totalUsedMem.Valid ? _totalUsedMem.LastValue : -1,
                gcUsedMemoryBytes = _gcUsedMem.Valid ? _gcUsedMem.LastValue : -1,
                drawCalls = SumCounts(_drawCallsDynamic, _drawCallsStatic, _drawCallsInstanced),
                batches = SumCounts(_batchesDynamic, _batchesStatic, _batchesInstanced),
                setPassCalls = _setPassCalls.Valid ? (int)_setPassCalls.LastValue : -1,
                triangles = _triangles.Valid ? _triangles.LastValue : -1,
                vertices = _vertices.Valid ? _vertices.LastValue : -1,
            };
            _frames.Add(sample);

            if (_frames.Count >= maxFrames)
            {
                Debug.Log($"[ProfilerRecorder] Max frames reached ({maxFrames}). Stopping.");
                StopRecording(true);
            }
        }

        public void StopRecording(bool save)
        {
            if (!IsRecording)
                return;

            IsRecording = false;
            DisposeRecorders();
            StopBinaryLog();

            if (save && _frames != null && _frames.Count > 0)
                SaveToJson();
        }

        private void SaveToJson()
        {
            var recording = new ProfileRecording
            {
                sessionId = _sessionId,
                startTimeUtc = _startUtc.ToString("o"),
                endTimeUtc = DateTime.UtcNow.ToString("o"),
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                maxFrames = maxFrames,
                frameCount = _frames.Count,
                frames = _frames.ToArray(),
            };

            string dir = GetRecordingsDir();
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"profile_{_sessionId}.json");
            File.WriteAllText(path, JsonUtility.ToJson(recording, true));

            LastSavedPath = path;
            Debug.Log($"[ProfilerRecorder] Saved {_frames.Count} frames to: {path}");
        }

        private static string GetRecordingsDir()
        {
            return Path.Combine(Application.persistentDataPath, "ProfileRecordings");
        }

        /// <summary>
        /// Deletes all binary capture files (*.data) in the recordings folder to free
        /// space, leaving the lightweight JSON counter files intact. Returns the number
        /// of files deleted.
        /// </summary>
        public static int ClearDataFiles()
        {
            string dir = GetRecordingsDir();
            if (!Directory.Exists(dir))
                return 0;

            int deleted = 0;
            foreach (string file in Directory.GetFiles(dir, "*.data"))
            {
                try
                {
                    File.Delete(file);
                    deleted++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[ProfilerRecorder] Failed to delete {file}: {e.Message}");
                }
            }

            Debug.Log($"[ProfilerRecorder] Cleared {deleted} .data file(s) from: {dir}");
            return deleted;
        }

        // ---------------------------------------------------------------- Binary profiler log
        // Full-capture .raw stream, loadable via Profiler window > Load Profile. This is a
        // separate system from the ProfilerRecorder counters above; the two run in parallel.
        // Guarded so it compiles to a no-op in non-development builds, where the profiler
        // collects no data anyway.

        private void StartBinaryLog()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (!captureBinaryLog)
                return;

            string dir = GetRecordingsDir();
            Directory.CreateDirectory(dir);

            // No extension: Unity appends ".raw" to the path while binary log is enabled.
            _binaryLogBasePath = Path.Combine(dir, $"profile_{_sessionId}");

            // Order matters: set the destination and format before enabling.
            UnityEngine.Profiling.Profiler.logFile = _binaryLogBasePath;
            UnityEngine.Profiling.Profiler.enableBinaryLog = true;
            UnityEngine.Profiling.Profiler.enabled = true;
            _binaryLogActive = true;

            Debug.Log($"[ProfilerRecorder] Binary log capturing to: {_binaryLogBasePath}.raw");
#endif
        }

        private void StopBinaryLog()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (!_binaryLogActive)
                return;

            UnityEngine.Profiling.Profiler.enabled = false;
            UnityEngine.Profiling.Profiler.enableBinaryLog = false;
            // Assigning an empty path closes and flushes the current .raw file.
            UnityEngine.Profiling.Profiler.logFile = "";
            _binaryLogActive = false;

            // Unity always writes "<base>.raw"; rename it to the ".data" extension the
            // Profiler window uses for saved captures. The file contents are the binary-log
            // format, which the Profiler detects from content (not from the extension).
            try
            {
                string rawFile = _binaryLogBasePath + ".raw";
                string dataFile = _binaryLogBasePath + ".data";
                if (File.Exists(rawFile))
                {
                    if (File.Exists(dataFile))
                        File.Delete(dataFile);
                    File.Move(rawFile, dataFile);
                    Debug.Log($"[ProfilerRecorder] Binary log saved to: {dataFile}");
                }
                else
                {
                    Debug.LogWarning($"[ProfilerRecorder] Expected binary log not found: {rawFile}");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProfilerRecorder] Failed to rename binary log to .data: {e.Message}");
            }
#endif
        }

        /// <summary>Sums the last values of up to three counters, ignoring invalid ones.
        /// Returns -1 if none of them are valid.</summary>
        private static int SumCounts(ProfilerRecorder a, ProfilerRecorder b, ProfilerRecorder c)
        {
            if (!a.Valid && !b.Valid && !c.Valid)
                return -1;

            long sum = 0;
            if (a.Valid) sum += a.LastValue;
            if (b.Valid) sum += b.LastValue;
            if (c.Valid) sum += c.LastValue;
            return (int)sum;
        }

        private void DisposeRecorders()
        {
            _mainThread.Dispose();
            _renderThread.Dispose();
            _gcAlloc.Dispose();
            _totalUsedMem.Dispose();
            _gcUsedMem.Dispose();
            _drawCallsDynamic.Dispose();
            _drawCallsStatic.Dispose();
            _drawCallsInstanced.Dispose();
            _batchesDynamic.Dispose();
            _batchesStatic.Dispose();
            _batchesInstanced.Dispose();
            _setPassCalls.Dispose();
            _triangles.Dispose();
            _vertices.Dispose();
        }

        private void OnDisable()
        {
            // Flush whatever we have if the app/editor stops mid-recording.
            if (IsRecording)
                StopRecording(true);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}