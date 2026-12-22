using System.IO;
using UnityEngine;

// BeatmapGenerator: creates a GRID beatmap .json for one song from its BPM and first-beat offset.
// How to use: fill in the fields, then click the component's ⋮ menu → "Generate Beatmap File".
// (The menu MusicCube → "Analyze Songs + Generate Beatmaps" does this for all songs at once.)
public class BeatmapGenerator : MonoBehaviour
{
    public enum Difficulty { Easy, Hard }

    [Header("Song")]
    public AudioClip song;
    public string songName = "Intuit";
    public float bpm = 91f;
    [Tooltip("Seconds from the start of the audio file to the first beat.")]
    public float firstBeatOffset = 0f;

    [Header("Beatmap settings")]
    [Tooltip("Easy = a tile every 2 beats. Hard = a tile on every beat.")]
    public Difficulty difficulty = Difficulty.Easy;
    [Range(1, 4)] public int laneCount = 2;
    public int leadInBeats = 4;
    public float endPaddingSeconds = 2f;
    public int randomSeed = 1;

    [ContextMenu("Generate Beatmap File")]
    public void Generate()
    {
#if UNITY_EDITOR
        if (song == null) { Debug.LogError("BeatmapGenerator: drag a song into the 'Song' field first."); return; }
        if (bpm <= 0) { Debug.LogError("BeatmapGenerator: BPM must be more than 0."); return; }

        var o = new BeatmapBuilder.Options { laneCount = laneCount, leadInBeats = leadInBeats, endPaddingSeconds = endPaddingSeconds, randomSeed = randomSeed };
        Beatmap map = BeatmapBuilder.BuildGrid(songName, song.name, bpm, firstBeatOffset, song.length, difficulty == Difficulty.Hard, o);
        string path = BeatmapFiles.Save(map, $"{songName}_{difficulty}_Grid.json");
        Debug.Log($"Beatmap saved: {path}  ({map.notes.Count} notes, {song.length:F1} s song)");
#endif
    }
}

// Where beatmaps live and how they are saved (editor only).
public static class BeatmapFiles
{
    public const string ResourcesFolder = "Beatmaps";                 // Assets/Resources/Beatmaps
    public const string SongsResourcesFolder = "Songs";               // Assets/Resources/Songs

    public static string ResultsFolder
    {
        get
        {
            string p = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Results"));
            Directory.CreateDirectory(p);
            return p;
        }
    }

#if UNITY_EDITOR
    public static string Save(Beatmap map, string fileName)
    {
        string folder = Path.Combine(Application.dataPath, "Resources", ResourcesFolder);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, fileName), JsonUtility.ToJson(map, true));
        UnityEditor.AssetDatabase.Refresh();
        return "Assets/Resources/" + ResourcesFolder + "/" + fileName;
    }
#endif
}
