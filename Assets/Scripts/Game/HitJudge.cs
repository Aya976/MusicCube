using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// HitJudge: reads the keyboard, matches each key press to a tile, and keeps the score.
//
// Timing: key presses come from the Input System as EVENTS with their own timestamp
// (CallbackContext.time). We convert that timestamp to song time with the Conductor,
// so the measured error is not rounded to the frame (~16 ms at 60 FPS).
// For comparison we also record the "frame-based" error that a simple implementation would get.
public class HitJudge : MonoBehaviour
{
    public enum Judgment { Perfect, Good, Miss }

    [Header("Timing windows (seconds, ±)")]
    public float perfectWindow = 0.050f;
    public float goodWindow = 0.100f;
    public float catchWindow = 0.150f;   // presses further than this from any tile are ignored

    public struct HitInfo
    {
        public TrackBuilder.Tile tile;
        public Judgment judgment;
        public bool pressed;           // false = the tile passed without a press
        public int pressedLane;
        public double pressTime;       // song time of the press (event timestamp)
        public double errorMs;         // press - tile time, from the event timestamp
        public double frameErrorMs;    // same, but using the frame's song position (for comparison)
    }

    public event Action<HitInfo> OnJudged;
    public event Action<int> OnStrayPress;   // press with no tile nearby (lane)

    // Score state
    public int Score { get; private set; }
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int Perfect { get; private set; }
    public int Good { get; private set; }
    public int Miss { get; private set; }
    public int Judged => Perfect + Good + Miss;
    public float Accuracy => Judged == 0 ? 100f : 100f * (Perfect + 0.5f * Good) / Judged;
    public readonly List<double> errorsMs = new List<double>();
    public bool Active { get; set; }
    /// Time.time of the last press per lane (for the on-screen key indicators)
    public readonly float[] lastPressTime = { -10f, -10f };

    struct Press { public int lane; public double time; }
    readonly Queue<Press> presses = new Queue<Press>();
    InputAction[] laneActions;
    TrackBuilder track;
    Conductor conductor;
    int laneCount = 2;
    int nextUnjudged;

    void Awake()
    {
        // Lane 0 (left): ← A F     Lane 1 (right): → D J     Space: any lane on 1-lane songs
        laneActions = new InputAction[3];
        laneActions[0] = MakeAction("Left", 0, "<Keyboard>/leftArrow", "<Keyboard>/a", "<Keyboard>/f");
        laneActions[1] = MakeAction("Right", 1, "<Keyboard>/rightArrow", "<Keyboard>/d", "<Keyboard>/j");
        laneActions[2] = MakeAction("Any", -1, "<Keyboard>/space");
    }

    InputAction MakeAction(string name, int lane, params string[] bindings)
    {
        var a = new InputAction(name, InputActionType.Button);
        foreach (var b in bindings) a.AddBinding(b);
        a.performed += ctx => { if (Active) presses.Enqueue(new Press { lane = lane, time = ctx.time }); };
        a.Enable();
        return a;
    }

    void OnDestroy()
    {
        if (laneActions != null) foreach (var a in laneActions) { a.Disable(); a.Dispose(); }
    }

    public void Begin(TrackBuilder t, Conductor c)
    {
        track = t; conductor = c;
        laneCount = t.LaneCount;
        Score = Combo = MaxCombo = Perfect = Good = Miss = 0;
        errorsMs.Clear();
        presses.Clear();
        nextUnjudged = 0;
        Active = true;
    }

    public void End() { Active = false; presses.Clear(); }

    public bool AllJudged => track != null && nextUnjudged >= track.tiles.Count;

    void Update()
    {
        if (!Active || track == null || conductor == null) return;
        double framePos = conductor.SongPosition;

        // 1. Handle key presses that arrived since the last frame
        while (presses.Count > 0)
        {
            var p = presses.Dequeue();
            int lane = p.lane;
            if (lane < 0) { if (laneCount == 1) lane = 0; else continue; }   // Space only on 1-lane songs
            if (laneCount == 1) lane = 0;
            if (lane >= 0 && lane < lastPressTime.Length) lastPressTime[lane] = Time.time;
            double pos = conductor.GetSongPositionAtRealtime(p.time);
            HandlePress(lane, pos, framePos);
        }

        // 2. Tiles that passed without a press become misses
        AdvancePointer();
        for (int i = nextUnjudged; i < track.tiles.Count; i++)
        {
            var t = track.tiles[i];
            if (t.time > framePos - goodWindow) break;
            if (t.state != TrackBuilder.TileState.Waiting) continue;
            Register(new HitInfo { tile = t, judgment = Judgment.Miss, pressed = false, pressedLane = -1 });
        }
        AdvancePointer();
    }

    void AdvancePointer()
    {
        while (nextUnjudged < track.tiles.Count && track.tiles[nextUnjudged].state != TrackBuilder.TileState.Waiting)
            nextUnjudged++;
    }

    void HandlePress(int lane, double pos, double framePos)
    {
        // Earliest waiting tile in this lane within the catch window
        TrackBuilder.Tile target = null;
        for (int i = nextUnjudged; i < track.tiles.Count; i++)
        {
            var t = track.tiles[i];
            if (t.time > pos + catchWindow) break;
            if (t.state != TrackBuilder.TileState.Waiting) continue;
            if (Math.Abs(t.time - pos) > catchWindow) continue;
            if (t.note.lane != lane && laneCount > 1) continue;
            target = t;
            break;
        }
        if (target == null) { OnStrayPress?.Invoke(lane); return; }

        double err = pos - target.time;
        double abs = Math.Abs(err);
        Judgment j = abs <= perfectWindow ? Judgment.Perfect : abs <= goodWindow ? Judgment.Good : Judgment.Miss;
        Register(new HitInfo
        {
            tile = target, judgment = j, pressed = true, pressedLane = lane, pressTime = pos,
            errorMs = err * 1000.0, frameErrorMs = (framePos - target.time) * 1000.0
        });
    }

    void Register(HitInfo h)
    {
        switch (h.judgment)
        {
            case Judgment.Perfect: Perfect++; Combo++; Score += 300 * Multiplier; break;
            case Judgment.Good: Good++; Combo++; Score += 100 * Multiplier; break;
            default: Miss++; Combo = 0; break;
        }
        MaxCombo = Mathf.Max(MaxCombo, Combo);
        if (h.pressed && h.judgment != Judgment.Miss) errorsMs.Add(h.errorMs);
        track.SetState(h.tile, h.judgment == Judgment.Miss ? TrackBuilder.TileState.Missed : TrackBuilder.TileState.Hit, h.judgment == Judgment.Perfect);
        OnJudged?.Invoke(h);
    }

    /// Combo multiplier: x1, rising by 0.1 per combo step up to x4 (integer part used for points)
    public int Multiplier => 1 + Mathf.Min(Combo, 30) / 10;
}
