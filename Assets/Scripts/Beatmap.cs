using System;
using System.Collections.Generic;

// The data inside a beatmap file (.json).
// One NoteData = one tile in the game: which beat it lands on, and which lane it is in.

[Serializable]
public class NoteData
{
    public float beat;   // beat number counted from the first beat (0 = first beat of the song)
    public int lane;     // 0 = left, 1 = right
}

[Serializable]
public class Beatmap
{
    public string songName;          // short id, e.g. "Galactic_Rap"
    public string displayName;       // shown in the menu
    public string audioFile;         // audio file name in Assets/Resources/Songs (without extension)
    public string credit;            // attribution text shown in the game
    public float bpm;
    public float firstBeatOffset;    // seconds from the start of the audio file to beat 0
    public string difficulty;        // "Easy" or "Hard"
    public string mapType;           // "Grid" (from BPM) or "Auto" (from beat detection)
    public int laneCount = 2;
    public List<NoteData> notes = new List<NoteData>();
}
