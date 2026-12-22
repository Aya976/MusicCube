using System.Text;
using System.IO;
using UnityEngine;

// AutoBeatmapGenerator: builds a beatmap AUTOMATICALLY from one song's audio (spectral-flux onsets),
// and can also ESTIMATE the BPM and first-beat offset for you.
// How to use: fill in the fields, then click the component's ⋮ menu → "Detect Beats and Generate Beatmap".
// (The menu MusicCube → "Analyze Songs + Generate Beatmaps" does this for all songs at once.)
public class AutoBeatmapGenerator : MonoBehaviour
{
    public enum Difficulty { Easy, Hard }

    [Header("Song")]
    public AudioClip song;
    public string songName = "Song";
    [Tooltip("Tick to use the BPM and offset estimated from the audio instead of the values below.")]
    public bool useEstimatedTempo = true;
    public float bpm = 120f;
    public float firstBeatOffset = 0f;

    [Header("Beatmap settings")]
    public Difficulty difficulty = Difficulty.Easy;
    [Range(1, 4)] public int laneCount = 2;
    public float minGapEasy = 0.9f;
    public float minGapHard = 0.4f;
    public bool snapToHalfBeats = true;
    public int randomSeed = 1;

    [Header("Detection settings (advanced)")]
    [Tooltip("Higher = fewer, stronger onsets. Lower = more onsets.")]
    public float sensitivityDelta = 0.35f;
    [Tooltip("0 = all frequencies. 4000 = focus on drums and bass.")]
    public float maxFrequencyHz = 0f;

    [ContextMenu("Detect Beats and Generate Beatmap")]
    public void Generate()
    {
#if UNITY_EDITOR
        if (song == null) { Debug.LogError("AutoBeatmapGenerator: drag a song into the 'Song' field first."); return; }
        var analysis = SongAnalysis.Analyze(song, new OnsetDetector.Settings { delta = sensitivityDelta, maxFrequencyHz = maxFrequencyHz });
        if (analysis == null) return;

        float useBpm = useEstimatedTempo ? analysis.grid.bpm : bpm;
        float useOffset = useEstimatedTempo ? (float)analysis.grid.firstBeatTime : firstBeatOffset;
        if (useEstimatedTempo) { bpm = useBpm; firstBeatOffset = useOffset; }

        var o = new BeatmapBuilder.Options { laneCount = laneCount, randomSeed = randomSeed };
        Beatmap map = BeatmapBuilder.BuildFromOnsets(songName, song.name, useBpm, useOffset, song.length,
            difficulty == Difficulty.Hard, analysis.result.onsets, minGapEasy, minGapHard, snapToHalfBeats, o);
        string path = BeatmapFiles.Save(map, $"{songName}_{difficulty}_Auto.json");
        string csv = SongAnalysis.SaveCsv(analysis, songName);

        Debug.Log($"Auto beatmap saved: {path}\n" +
                  $"{analysis.result.onsets.Count} onsets in {analysis.milliseconds} ms | estimated {analysis.grid.bpm:F2} BPM, first beat {analysis.grid.firstBeatTime:F3} s, confidence {analysis.grid.confidence:F1} | " +
                  $"{map.notes.Count} tiles on {difficulty}\nAnalysis CSV: {csv}");
#endif
    }
}

// Shared analysis helpers (read samples, run detection, save CSV).
public static class SongAnalysis
{
    public class Data
    {
        public OnsetDetector.Result result;
        public OnsetDetector.BeatGrid grid;
        public long milliseconds;
        public double length;
    }

    public static float[] ReadMono(AudioClip clip)
    {
        clip.LoadAudioData();
        float[] data = new float[clip.samples * clip.channels];
        if (!clip.GetData(data, 0))
        {
            Debug.LogError($"Could not read the audio of '{clip.name}'. Select it and set Load Type = Decompress On Load, then Apply.");
            return null;
        }
        int ch = clip.channels;
        if (ch == 1) return data;
        float[] mono = new float[clip.samples];
        for (int i = 0; i < clip.samples; i++)
        {
            float s = 0f;
            for (int c = 0; c < ch; c++) s += data[i * ch + c];
            mono[i] = s / ch;
        }
        return mono;
    }

    public static Data Analyze(AudioClip clip, OnsetDetector.Settings settings = null)
    {
        float[] mono = ReadMono(clip);
        if (mono == null) return null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = OnsetDetector.Detect(mono, clip.frequency, settings);
        var grid = OnsetDetector.EstimateBeatGrid(result);
        sw.Stop();
        return new Data { result = result, grid = grid, milliseconds = sw.ElapsedMilliseconds, length = clip.length };
    }

    /// Saves frame-by-frame flux, threshold and onsets to Results/onsets_<song>.csv
    public static string SaveCsv(Data d, string songName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("frame,time_s,flux,threshold,is_onset");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var r = d.result;
        for (int f = 0; f < r.flux.Length; f++)
            sb.AppendLine(string.Format(inv, "{0},{1:F4},{2:F4},{3:F4},{4}", f, r.frameTime[f], r.flux[f], r.threshold[f], r.isOnset[f] ? 1 : 0));
        string path = Path.Combine(BeatmapFiles.ResultsFolder, $"onsets_{songName}.csv");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
