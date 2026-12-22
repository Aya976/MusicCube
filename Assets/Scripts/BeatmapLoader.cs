using UnityEngine;

// BeatmapLoader: reads a beatmap .json file when the game starts,
// and gives the Conductor the right song, BPM and first-beat offset.
// Other scripts (tiles, scoring) read the notes from BeatmapLoader.Instance.Map.notes
public class BeatmapLoader : MonoBehaviour
{
    public static BeatmapLoader Instance { get; private set; }

    [Tooltip("The beatmap .json file from Assets/Beatmaps")]
    public TextAsset beatmapFile;
    [Tooltip("The song that matches the beatmap")]
    public AudioClip song;

    public Beatmap Map { get; private set; }

    void Awake()
    {
        Instance = this;

        if (beatmapFile == null) { Debug.LogError("BeatmapLoader: drag a beatmap .json into 'Beatmap File'."); return; }
        Map = JsonUtility.FromJson<Beatmap>(beatmapFile.text);

        Conductor conductor = GetComponent<Conductor>();
        if (conductor == null) conductor = FindAnyObjectByType<Conductor>();
        if (conductor == null) { Debug.LogError("BeatmapLoader: no Conductor found in the scene."); return; }

        // Give the conductor the values from the file (Conductor uses them in its Start)
        conductor.bpm = Map.bpm;
        conductor.firstBeatOffset = Map.firstBeatOffset;
        if (song != null) conductor.GetComponent<AudioSource>().clip = song;

        Debug.Log($"Loaded beatmap '{Map.songName}' ({Map.difficulty}): {Map.notes.Count} notes, {Map.bpm} BPM, offset {Map.firstBeatOffset} s");
    }
}
