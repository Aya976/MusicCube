using System.Collections.Generic;
using UnityEngine;

// SongLibrary: finds every song and its beatmaps at runtime.
// Songs:    Assets/Resources/Songs/<audioFile>.wav/.mp3
// Beatmaps: Assets/Resources/Beatmaps/<audioFile>_<Easy|Hard>_<Grid|Auto>.json
public class SongLibrary
{
    public class Song
    {
        public string audioFile, displayName, credit;
        public float bpm;
        public AudioClip clip;
        public readonly Dictionary<string, Beatmap> maps = new Dictionary<string, Beatmap>();
        public Beatmap Get(string difficulty, string mapType)
        {
            maps.TryGetValue(difficulty + "_" + mapType, out var m);
            return m;
        }
    }

    public readonly List<Song> songs = new List<Song>();

    public void Load()
    {
        songs.Clear();
        var byFile = new Dictionary<string, Song>();
        foreach (var ta in Resources.LoadAll<TextAsset>(BeatmapFiles.ResourcesFolder))
        {
            Beatmap m;
            try { m = JsonUtility.FromJson<Beatmap>(ta.text); } catch { continue; }
            if (m == null || string.IsNullOrEmpty(m.audioFile) || m.notes == null || m.notes.Count == 0) continue;
            if (string.IsNullOrEmpty(m.mapType)) m.mapType = "Grid";

            if (!byFile.TryGetValue(m.audioFile, out var song))
            {
                var clip = Resources.Load<AudioClip>(BeatmapFiles.SongsResourcesFolder + "/" + m.audioFile);
                if (clip == null) { Debug.LogWarning($"Beatmap '{ta.name}' needs audio '{m.audioFile}' in Assets/Resources/Songs, not found."); continue; }
                song = new Song
                {
                    audioFile = m.audioFile,
                    displayName = string.IsNullOrEmpty(m.displayName) ? m.audioFile : m.displayName,
                    credit = m.credit,
                    bpm = m.bpm,
                    clip = clip
                };
                byFile[m.audioFile] = song;
                songs.Add(song);
            }
            song.maps[m.difficulty + "_" + m.mapType] = m;
        }
        songs.Sort((a, b) => a.bpm.CompareTo(b.bpm));   // slow to fast
    }
}
