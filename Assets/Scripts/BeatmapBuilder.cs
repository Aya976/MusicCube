using System;
using System.Collections.Generic;

// BeatmapBuilder: turns song information into a list of tiles (a Beatmap).
// Two methods:
//   Grid - one tile every N beats on the BPM grid (needs only BPM + first-beat offset).
//   Auto - one tile on each strong onset found by OnsetDetector, snapped to the nearest half beat.
// Pure C# so it can be used from the editor tools, the generator components and tests.
public static class BeatmapBuilder
{
    public class Options
    {
        public int laneCount = 2;
        public int leadInBeats = 4;            // empty beats at the start so the player can get ready
        public float endPaddingSeconds = 2f;   // no tiles in the last seconds
        public int randomSeed = 1;             // same seed = same lane pattern (repeatable tests)
        public int maxSameLaneInRow = 3;       // avoid long runs on one side
    }

    static Beatmap NewMap(string songName, string audioFile, float bpm, float offset, string difficulty, string mapType, Options o)
    {
        return new Beatmap
        {
            songName = songName,
            displayName = songName.Replace('_', ' '),
            audioFile = audioFile,
            bpm = bpm,
            firstBeatOffset = offset,
            difficulty = difficulty,
            mapType = mapType,
            laneCount = o.laneCount
        };
    }

    /// Grid beatmap: Easy = a tile every 2 beats, Hard = a tile every beat.
    public static Beatmap BuildGrid(string songName, string audioFile, float bpm, float offset,
                                    double songLength, bool hard, Options o = null)
    {
        if (o == null) o = new Options();
        var map = NewMap(songName, audioFile, bpm, offset, hard ? "Hard" : "Easy", "Grid", o);
        double spb = 60.0 / bpm;
        int lastBeat = (int)Math.Floor((songLength - offset - o.endPaddingSeconds) / spb);
        int step = hard ? 1 : 2;
        var beats = new List<float>();
        for (int b = o.leadInBeats; b <= lastBeat; b += step) beats.Add(b);
        AssignLanes(map, beats, o);
        return map;
    }

    /// Auto beatmap from detected onsets: keep the strongest onsets that are at least minGap apart,
    /// then snap them to the nearest half beat so tiles stay on the musical grid.
    public static Beatmap BuildFromOnsets(string songName, string audioFile, float bpm, float offset,
                                          double songLength, bool hard, List<OnsetDetector.Onset> onsets,
                                          float minGapEasy = 0.9f, float minGapHard = 0.4f,
                                          bool snapToHalfBeats = true, Options o = null)
    {
        if (o == null) o = new Options();
        var map = NewMap(songName, audioFile, bpm, offset, hard ? "Hard" : "Easy", "Auto", o);
        double spb = 60.0 / bpm;
        float minGap = hard ? minGapHard : minGapEasy;
        double lastTime = songLength - o.endPaddingSeconds;

        var candidates = new List<OnsetDetector.Onset>();
        foreach (var on in onsets)
        {
            double beat = (on.time - offset) / spb;
            if (beat < o.leadInBeats || on.time > lastTime) continue;
            candidates.Add(on);
        }
        candidates.Sort((a, b) => b.strength.CompareTo(a.strength));   // strongest first

        var chosen = new List<double>();
        foreach (var on in candidates)
        {
            bool tooClose = false;
            foreach (double t in chosen) if (Math.Abs(t - on.time) < minGap) { tooClose = true; break; }
            if (!tooClose) chosen.Add(on.time);
        }
        chosen.Sort();

        var beats = new List<float>();
        float last = float.NegativeInfinity;
        foreach (double t in chosen)
        {
            float b = (float)((t - offset) / spb);
            if (snapToHalfBeats) b = (float)(Math.Round(b * 2.0) / 2.0);
            if (b <= last) continue;
            beats.Add(b);
            last = b;
        }
        AssignLanes(map, beats, o);
        return map;
    }

    static void AssignLanes(Beatmap map, List<float> beats, Options o)
    {
        var rng = new Random(o.randomSeed);
        int prevLane = -1, run = 0;
        foreach (float b in beats)
        {
            int lane = rng.Next(o.laneCount);
            if (o.laneCount > 1 && lane == prevLane && run >= o.maxSameLaneInRow)
                lane = (lane + 1 + rng.Next(o.laneCount - 1)) % o.laneCount;
            run = lane == prevLane ? run + 1 : 1;
            prevLane = lane;
            map.notes.Add(new NoteData { beat = b, lane = lane });
        }
    }
}
