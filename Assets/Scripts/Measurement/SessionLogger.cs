using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// SessionLogger: saves everything we need for the evaluation as CSV files in the Results folder
// (next to the Assets folder in the editor, next to the .exe in a build).
//   Results/hits.csv      one row per tile: timing error, judgment, ... (all sessions)
//   Results/sessions.csv  one row per play: score, accuracy, mean error, FPS, ...
//   Results/frames/frames_<session>.csv  frame times of one play (for FPS analysis)
public class SessionLogger
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public string SessionId { get; private set; }
    public static string ResultsFolder
    {
        get
        {
            string p = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Results"));
            Directory.CreateDirectory(p);
            return p;
        }
    }

    string player, song, difficulty, mapType;
    float bpm, latencyMs;
    StreamWriter frames;
    readonly List<float> frameMs = new List<float>();
    readonly StringBuilder hits = new StringBuilder();
    int frameIndex;

    public void Begin(string playerName, Beatmap map, float latencyOffsetSeconds)
    {
        SessionId = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        player = Clean(playerName); song = Clean(map.audioFile); difficulty = map.difficulty; mapType = map.mapType;
        bpm = map.bpm; latencyMs = latencyOffsetSeconds * 1000f;
        hits.Clear(); frameMs.Clear(); frameIndex = 0;

        string dir = Path.Combine(ResultsFolder, "frames");
        Directory.CreateDirectory(dir);
        frames = new StreamWriter(Path.Combine(dir, $"frames_{SessionId}.csv"));
        frames.WriteLine("frame,realtime_s,delta_ms,song_pos_s");
    }

    static string Clean(string s) => string.IsNullOrEmpty(s) ? "unknown" : s.Replace(",", " ");

    public void LogFrame(double songPos)
    {
        if (frames == null) return;
        float ms = Time.unscaledDeltaTime * 1000f;
        if (frameIndex > 0) frameMs.Add(ms);   // the first frame's delta belongs to the menu
        frames.WriteLine(string.Format(Inv, "{0},{1:F5},{2:F3},{3:F5}", frameIndex, Time.realtimeSinceStartupAsDouble, ms, songPos));
        frameIndex++;
    }

    public void LogHit(HitJudge.HitInfo h)
    {
        hits.AppendLine(string.Format(Inv,
            "{0},{1},{2},{3},{4},{5:F2},{6:F1},{7},{8:F2},{9:F4},{10},{11},{12},{13},{14},{15}",
            SessionId, player, song, difficulty, mapType, bpm, latencyMs,
            h.tile.index, h.tile.note.beat, h.tile.time, h.tile.note.lane,
            h.pressed ? h.pressedLane.ToString() : "",
            h.pressed ? h.pressTime.ToString("F4", Inv) : "",
            h.pressed ? h.errorMs.ToString("F2", Inv) : "",
            h.pressed ? h.frameErrorMs.ToString("F2", Inv) : "",
            h.judgment));
    }

    /// Finish the session: write hits and a summary row. Returns the summary text for the results screen.
    public Summary End(HitJudge judge, bool completed)
    {
        if (frames != null) { frames.Close(); frames = null; }

        string hitsPath = Path.Combine(ResultsFolder, "hits.csv");
        if (!File.Exists(hitsPath))
            File.WriteAllText(hitsPath, "session,player,song,difficulty,map_type,bpm,latency_offset_ms,note_index,note_beat,note_time_s,lane,pressed_lane,press_time_s,error_ms,frame_error_ms,judgment\n");
        File.AppendAllText(hitsPath, hits.ToString());

        var s = new Summary();
        s.notes = judge.Judged;
        s.perfect = judge.Perfect; s.good = judge.Good; s.miss = judge.Miss;
        s.accuracy = judge.Accuracy; s.score = judge.Score; s.maxCombo = judge.MaxCombo;
        Stats(judge.errorsMs, out s.meanErr, out s.stdErr, out s.meanAbsErr);

        if (frameMs.Count > 0)
        {
            var sorted = new List<float>(frameMs);
            sorted.Sort();
            double total = 0; foreach (var f in frameMs) total += f;
            s.avgFps = (float)(1000.0 * frameMs.Count / total);
            float p99 = sorted[Mathf.Clamp((int)(sorted.Count * 0.99f), 0, sorted.Count - 1)];
            s.low1Fps = 1000f / Mathf.Max(0.001f, p99);
        }

        string sessPath = Path.Combine(ResultsFolder, "sessions.csv");
        if (!File.Exists(sessPath))
            File.WriteAllText(sessPath, "session,date,player,song,difficulty,map_type,bpm,completed,notes,perfect,good,miss,accuracy_pct,score,max_combo,mean_error_ms,std_error_ms,mean_abs_error_ms,avg_fps,low1_fps,latency_offset_ms,device,gpu\n");
        File.AppendAllText(sessPath, string.Format(Inv,
            "{0},{1},{2},{3},{4},{5},{6:F2},{7},{8},{9},{10},{11},{12:F2},{13},{14},{15:F2},{16:F2},{17:F2},{18:F1},{19:F1},{20:F1},{21},{22}\n",
            SessionId, DateTime.Now.ToString("yyyy-MM-dd HH:mm"), player, song, difficulty, mapType, bpm, completed ? 1 : 0,
            s.notes, s.perfect, s.good, s.miss, s.accuracy, s.score, s.maxCombo, s.meanErr, s.stdErr, s.meanAbsErr,
            s.avgFps, s.low1Fps, latencyMs, Clean(SystemInfo.processorType), Clean(SystemInfo.graphicsDeviceName)));
        return s;
    }

    public static void Stats(List<double> v, out float mean, out float std, out float meanAbs)
    {
        mean = std = meanAbs = 0f;
        if (v.Count == 0) return;
        double m = 0, a = 0;
        foreach (var x in v) { m += x; a += Math.Abs(x); }
        m /= v.Count; a /= v.Count;
        double var = 0;
        foreach (var x in v) var += (x - m) * (x - m);
        mean = (float)m; meanAbs = (float)a;
        std = (float)Math.Sqrt(var / Math.Max(1, v.Count - 1));
    }

    public class Summary
    {
        public int notes, perfect, good, miss, score, maxCombo;
        public float accuracy, meanErr, stdErr, meanAbsErr, avgFps, low1Fps;
    }
}
