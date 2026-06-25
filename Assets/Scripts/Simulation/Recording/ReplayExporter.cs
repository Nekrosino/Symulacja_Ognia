using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace FireSimulation.Recording
{
    /// <summary>
    /// Serialises the snapshots held by <see cref="SimulationRecorder"/> to a JSON replay file.
    /// The recorder captures state during the run; this component flushes it to disk for external
    /// replay / analysis (e.g. the project's Python analytics pipeline).
    ///
    /// Per-frame state bytes (one byte per cell) are Base64-encoded so the document stays valid JSON.
    /// </summary>
    [Serializable]
    public class ReplayFrame
    {
        public int tick;
        public string stateBase64;
    }

    [Serializable]
    public class ReplayDocument
    {
        public int width;
        public int height;
        public int frameCount;
        public List<ReplayFrame> frames = new List<ReplayFrame>();
    }

    public class ReplayExporter : MonoBehaviour
    {
        [Header("References")]
        public SimulationRecorder Recorder;

        [Tooltip("Grid width/height — needed to interpret the flat per-cell state bytes")]
        public int GridWidth = 512;
        public int GridHeight = 512;

        /// <summary>Build the in-memory replay document from the recorder's snapshots.</summary>
        public ReplayDocument BuildDocument()
        {
            var doc = new ReplayDocument { width = GridWidth, height = GridHeight };
            if (Recorder == null) return doc;

            int count = Recorder.SnapshotCount;
            for (int i = 0; i < count; i++)
            {
                byte[] state = Recorder.GetSnapshot(i);
                if (state == null) continue;
                doc.frames.Add(new ReplayFrame
                {
                    tick = Recorder.GetSnapshotTick(i),
                    stateBase64 = Convert.ToBase64String(state)
                });
            }
            doc.frameCount = doc.frames.Count;
            return doc;
        }

        /// <summary>Write the replay to <paramref name="path"/> (defaults to persistentDataPath).</summary>
        public string Export(string path = null)
        {
            path ??= Path.Combine(Application.persistentDataPath,
                $"Replay_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            try
            {
                var doc = BuildDocument();
                File.WriteAllText(path, JsonUtility.ToJson(doc, false), Encoding.UTF8);
                Debug.Log($"[ReplayExporter] Replay exported ({doc.frameCount} frames) to {path}");
                return path;
            }
            catch (Exception e)
            {
                Debug.LogError($"[ReplayExporter] Failed to export replay: {e.Message}");
                return null;
            }
        }

        /// <summary>Decode one frame's Base64 state back to raw per-cell bytes.</summary>
        public static byte[] DecodeFrame(ReplayFrame frame)
            => frame == null || string.IsNullOrEmpty(frame.stateBase64)
                ? null : Convert.FromBase64String(frame.stateBase64);

        /// <summary>Load a previously exported replay document from disk.</summary>
        public static ReplayDocument Load(string path)
        {
            if (!File.Exists(path)) return null;
            return JsonUtility.FromJson<ReplayDocument>(File.ReadAllText(path, Encoding.UTF8));
        }
    }
}
