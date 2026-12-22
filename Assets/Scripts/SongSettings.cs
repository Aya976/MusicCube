using System;
using System.Collections.Generic;

// Settings for every song, stored in Assets/Resources/Songs/song_settings.json
// The analysis tool fills in the ESTIMATED values. To override them, type your own
// bpm / firstBeatOffset (leave bpm = 0 and firstBeatOffset = -1 to use the estimates).
[Serializable]
public class SongSetting
{
    public string audioFile;          // file name in Assets/Resources/Songs (without extension)
    public string displayName;        // name shown in the menu
    public string credit;             // attribution text
    public float bpm = 0f;            // 0 = use estimatedBpm
    public float firstBeatOffset = -1f; // -1 = use estimatedOffset
    public float estimatedBpm;        // written by the analysis tool
    public float estimatedOffset;     // written by the analysis tool
    public float confidence;          // written by the analysis tool (> 3 = clear beat)

    public float UsedBpm => bpm > 0 ? bpm : estimatedBpm;
    public float UsedOffset => firstBeatOffset >= 0 ? firstBeatOffset : estimatedOffset;
}

[Serializable]
public class SongSettingsList
{
    public List<SongSetting> songs = new List<SongSetting>();

    public SongSetting Find(string audioFile)
    {
        foreach (var s in songs) if (s.audioFile == audioFile) return s;
        return null;
    }
}
