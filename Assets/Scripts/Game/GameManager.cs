using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// GameManager: runs the whole game - menu, playing, results, calibration and sync test.
// It connects the parts: Conductor (clock) → TrackBuilder (tiles) → PlayerCube (bounce)
// → HitJudge (input + score) → Effects + SessionLogger (feedback + CSV results).
public class GameManager : MonoBehaviour
{
    enum State { Menu, Playing, Results, Calibration, SyncTest }
    State state = State.Menu;

    Conductor conductor;
    TrackBuilder track;
    PlayerCube player;
    HitJudge judge;
    Effects effects;
    CalibrationMode calibration;
    SyncTest syncTest;
    readonly SongLibrary library = new SongLibrary();
    readonly SessionLogger logger = new SessionLogger();
    Camera cam;
    InputAction escape;

    // Menu selection
    int songIndex;
    string difficulty = "Easy";
    string mapType = "Grid";
    string playerName;

    // Current play
    SongLibrary.Song song;
    Beatmap map;
    SessionLogger.Summary summary;
    bool newHighScore;
    float endTimer = -1f;
    string popupText, popupDetail;
    Color popupColor;
    float popupTime = -10f;
    string message;

    GUIStyle bigRight, bodyRight, popupStyle, titleCenter;

    void Awake()
    {
        conductor = FindAnyObjectByType<Conductor>();
        cam = Camera.main;
        track = gameObject.AddComponent<TrackBuilder>();
        player = gameObject.AddComponent<PlayerCube>();
        judge = gameObject.AddComponent<HitJudge>();
        effects = gameObject.AddComponent<Effects>();
        calibration = gameObject.AddComponent<CalibrationMode>();
        syncTest = gameObject.AddComponent<SyncTest>();
        judge.OnJudged += OnJudged;

        escape = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
        escape.Enable();

        library.Load();
        playerName = GameSettings.PlayerName;
        if (library.songs.Count == 0)
            message = "No songs found. In the Unity menu choose MusicCube → 1. Analyze Songs + Generate Beatmaps (songs go in Assets/Resources/Songs).";
    }

    void OnDestroy() { if (escape != null) { escape.Disable(); escape.Dispose(); } }

    // ------------------------------------------------------------------ flow

    void StartGame()
    {
        if (library.songs.Count == 0) return;
        song = library.songs[songIndex];
        map = song.Get(difficulty, mapType);
        if (map == null) { message = $"No {difficulty} {mapType} beatmap for this song. Run MusicCube → Analyze Songs again."; return; }
        GameSettings.PlayerName = playerName;

        float spb = 60f / map.bpm;
        track.Build(map, spb);
        player.SetPath(track);
        player.Show();
        conductor.latencyOffset = GameSettings.LatencyOffset;
        conductor.Source.volume = 1f;
        conductor.Play(song.clip, map.bpm, map.firstBeatOffset, 1.5);
        judge.Begin(track, conductor);
        logger.Begin(playerName, map, conductor.latencyOffset);
        endTimer = -1f;
        popupTime = -10f;
        message = null;
        state = State.Playing;
    }

    void FinishGame(bool completed)
    {
        judge.End();
        conductor.Stop();
        summary = logger.End(judge, completed);
        newHighScore = completed && GameSettings.TrySetHighScore(map, judge.Score);
        state = completed ? State.Results : State.Menu;
        if (!completed) ToMenu();
    }

    void ToMenu()
    {
        conductor.Stop();
        track.Clear();
        state = State.Menu;
    }

    void OnJudged(HitJudge.HitInfo h)
    {
        logger.LogHit(h);
        popupTime = Time.time;
        switch (h.judgment)
        {
            case HitJudge.Judgment.Perfect:
                popupText = "PERFECT"; popupColor = UIKit.Gold;
                effects.Burst(h.tile.position + Vector3.up * 0.3f, Color.white, 14);
                break;
            case HitJudge.Judgment.Good:
                popupText = "GOOD"; popupColor = UIKit.Cyan;
                effects.Burst(h.tile.position + Vector3.up * 0.3f, h.tile.color, 8);
                break;
            default:
                popupText = "MISS"; popupColor = UIKit.Red;
                break;
        }
        popupDetail = h.pressed ? (h.errorMs >= 0 ? $"+{h.errorMs:F0} ms (late)" : $"{h.errorMs:F0} ms (early)") : "";
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        bool back = escape.WasPressedThisFrame();
        switch (state)
        {
            case State.Menu:
                player.Show();
                player.Idle(new Vector3(0f, 1.2f, 0f));
                PlaceCamera(new Vector3(0f, 2.6f, -6.5f), new Vector3(0f, 1.2f, 0f));
                break;

            case State.Playing:
                UpdatePlaying(back);
                break;

            case State.Results:
                if (back) ToMenu();
                break;

            case State.Calibration:
                PlaceCamera(new Vector3(0f, 2.2f, -7f), new Vector3(0f, 1.2f, 0f));
                if (back) { calibration.Cancel(); ToMenu(); }
                break;

            case State.SyncTest:
                PlaceCamera(new Vector3(0f, 2.4f, -8f), new Vector3(0f, 1.2f, 0f));
                if (back) { syncTest.Stop(); }
                break;
        }
    }

    void UpdatePlaying(bool back)
    {
        double beats = conductor.SongPositionInBeats;
        double pos = conductor.SongPosition;
        track.Animate(beats);
        player.Animate(beats);
        logger.LogFrame(pos);

        Vector3 p = player.Position;
        Vector3 camPos = cam.transform.position;
        camPos.x = Mathf.Lerp(camPos.x, p.x * 0.5f, 1f - Mathf.Exp(-6f * Time.deltaTime));
        camPos.y = 4.6f;
        camPos.z = p.z - 8f;
        cam.transform.position = camPos;
        cam.transform.LookAt(new Vector3(p.x * 0.3f, 0.6f, p.z + 7f));

        if (back) { FinishGame(false); return; }

        // End of the map: fade out the music, then show results
        double lastTime = track.tiles.Count > 0 ? track.tiles[track.tiles.Count - 1].time : 0;
        if (!conductor.IsPlaying && conductor.StoppedEarly)
        {
            // The audio stopped in the middle of the song (e.g. audio device changed): don't count this run
            message = "The music stopped unexpectedly, so this run was not counted. Please play it again.";
            FinishGame(false);
            return;
        }
        if (endTimer < 0f && ((judge.AllJudged && pos > lastTime + 1.0) || (!conductor.IsPlaying && pos > 0)))
            endTimer = 0f;
        if (endTimer >= 0f)
        {
            endTimer += Time.deltaTime;
            conductor.Source.volume = Mathf.Clamp01(1f - endTimer / 1.5f);
            if (endTimer >= 1.5f) FinishGame(true);
        }
    }

    void PlaceCamera(Vector3 pos, Vector3 lookAt)
    {
        cam.transform.position = pos;
        cam.transform.LookAt(lookAt);
    }

    // ------------------------------------------------------------------ UI

    void OnGUI()
    {
        UIKit.Init();
        // Safety: after a script reload during Play mode some data is lost - go back to the menu
        if ((state == State.Results && (summary == null || song == null || map == null)) ||
            (state == State.Playing && (song == null || map == null)))
        {
            state = State.Menu;
            track.Clear();
            conductor.Stop();
            return;
        }
        if (bigRight == null || popupStyle == null || titleCenter == null || bodyRight == null || bigRight.fontSize != UIKit.Big.fontSize)
        {
            bigRight = new GUIStyle(UIKit.Big) { alignment = TextAnchor.MiddleRight };
            bodyRight = new GUIStyle(UIKit.Body) { alignment = TextAnchor.MiddleRight };
            popupStyle = new GUIStyle(UIKit.Big) { fontSize = Mathf.RoundToInt(72 * UIKit.S) };
            titleCenter = new GUIStyle(UIKit.H2) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(48 * UIKit.S) };
        }
        switch (state)
        {
            case State.Menu: DrawMenu(); break;
            case State.Playing: DrawHud(); break;
            case State.Results: DrawResults(); break;
            case State.Calibration: DrawCalibration(); break;
            case State.SyncTest: DrawSyncTest(); break;
        }
    }

    void DrawMenu()
    {
        UIKit.Shadowed(UIKit.R(0, 50, 1920, 110), "MUSIC CUBE", UIKit.Title, Color.white);
        GUI.Label(UIKit.R(0, 155, 1920, 40), "Bounce to the beat  •  Multimedia & Virtual Reality 2026–2027", UIKit.Center);

        // Left: songs
        UIKit.Panel(UIKit.R(150, 220, 840, 660));
        GUI.Label(UIKit.R(180, 235, 600, 50), "SONG", UIKit.H2);
        if (library.songs.Count == 0)
        {
            GUI.Label(UIKit.R(180, 300, 780, 300), message, UIKit.Body);
        }
        else
        {
            for (int i = 0; i < library.songs.Count && i < 7; i++)
            {
                var s = library.songs[i];
                if (UIKit.Toggle(UIKit.R(180, 300 + i * 78, 780, 66), $"{s.displayName}     {s.bpm:0} BPM", i == songIndex)) songIndex = i;
            }
            var sel = library.songs[songIndex];
            if (!string.IsNullOrEmpty(sel.credit)) GUI.Label(UIKit.R(180, 840, 780, 36), "Music: " + sel.credit, UIKit.Small);
        }

        // Right: options
        UIKit.Panel(UIKit.R(1030, 220, 740, 660));
        GUI.Label(UIKit.R(1060, 235, 600, 50), "DIFFICULTY", UIKit.H2);
        if (UIKit.Toggle(UIKit.R(1060, 295, 330, 62), "EASY", difficulty == "Easy")) difficulty = "Easy";
        if (UIKit.Toggle(UIKit.R(1410, 295, 330, 62), "HARD", difficulty == "Hard")) difficulty = "Hard";

        GUI.Label(UIKit.R(1060, 380, 600, 50), "BEATMAP", UIKit.H2);
        if (UIKit.Toggle(UIKit.R(1060, 440, 330, 62), "GRID (BPM)", mapType == "Grid")) mapType = "Grid";
        if (UIKit.Toggle(UIKit.R(1410, 440, 330, 62), "AUTO (DETECTED)", mapType == "Auto")) mapType = "Auto";

        GUI.Label(UIKit.R(1060, 525, 300, 50), "PLAYER", UIKit.H2);
        playerName = GUI.TextField(UIKit.R(1250, 530, 490, 50), playerName ?? "", 24, UIKit.Field);

        float lat = GameSettings.LatencyOffset * 1000f;
        GUI.Label(UIKit.R(1060, 600, 680, 40), $"Calibration offset: {(lat >= 0 ? "+" : "")}{lat:F0} ms", UIKit.Body);
        if (library.songs.Count > 0)
        {
            var m = library.songs[songIndex].Get(difficulty, mapType);
            GUI.Label(UIKit.R(1060, 645, 680, 40), m != null ? $"Tiles: {m.notes.Count}      High score: {GameSettings.GetHighScore(m)}" : "This beatmap is missing", UIKit.Body);
        }
        if (!string.IsNullOrEmpty(message) && library.songs.Count > 0) GUI.Label(UIKit.R(1060, 700, 680, 120), message, UIKit.Small);
        if (UIKit.Toggle(UIKit.R(1060, 815, 680, 55), syncTest.injectStalls ? "SYNC TEST LAG SPIKES: ON" : "SYNC TEST LAG SPIKES: OFF", syncTest.injectStalls)) syncTest.injectStalls = !syncTest.injectStalls;

        // Bottom buttons
        if (GUI.Button(UIKit.R(150, 910, 520, 90), "PLAY", UIKit.ButtonOn)) StartGame();
        if (GUI.Button(UIKit.R(700, 910, 330, 90), "CALIBRATE", UIKit.Button)) { player.Hide(); state = State.Calibration; calibration.Begin(conductor, false); }
        if (GUI.Button(UIKit.R(1060, 910, 330, 90), "SYNC TEST", UIKit.Button)) StartSyncTest();
        if (GUI.Button(UIKit.R(1420, 910, 350, 90), "QUIT", UIKit.Button)) Quit();

        GUI.Label(UIKit.R(0, 1020, 1920, 40), "Left lane: ← A F      Right lane: → D J      Esc: back", UIKit.Center);
    }

    void StartSyncTest()
    {
        if (library.songs.Count == 0) return;
        var s = library.songs[songIndex];
        var m = s.Get("Easy", "Grid") ?? s.Get(difficulty, mapType);
        if (m == null) return;
        player.Hide();
        state = State.SyncTest;
        syncTest.Begin(conductor, s.clip, m.bpm, m.firstBeatOffset);
    }

    void DrawHud()
    {
        double pos = conductor.SongPosition;
        GUI.Label(UIKit.R(40, 25, 1000, 45), $"{song.displayName}  •  {map.difficulty}  •  {map.mapType}", UIKit.Body);
        UIKit.Shadowed(UIKit.R(1300, 15, 590, 80), judge.Score.ToString("N0"), bigRight, Color.white);
        GUI.Label(UIKit.R(1300, 95, 590, 40), $"{judge.Accuracy:F1}%   x{judge.Multiplier}", bodyRight);

        if (judge.Combo >= 2) UIKit.Shadowed(UIKit.R(0, 110, 1920, 80), $"{judge.Combo} COMBO", UIKit.Big, UIKit.Gold);

        double firstTile = track.tiles.Count > 0 ? track.tiles[0].time : 0;
        if (pos < firstTile - 0.2)
        {
            double left = firstTile - pos;
            UIKit.Shadowed(UIKit.R(0, 420, 1920, 100), left > 3 ? "GET READY" : Mathf.CeilToInt((float)left).ToString(), UIKit.Big, Color.white);
            UIKit.Shadowed(UIKit.R(0, 530, 1920, 50), "Press the key when the cube LANDS on a tile", UIKit.Center, Color.white);
            GUI.Label(UIKit.R(0, 580, 1920, 50), "<b><color=#40D9FF>Blue tile: ← / A / F</color>          <color=#FF59D9>Pink tile: → / D / J</color></b>", UIKit.Center);
        }

        // Key indicators: light up when a key press is received
        if (track.LaneCount > 1)
        {
            for (int lane = 0; lane < 2; lane++)
            {
                float k = Mathf.Clamp01(1f - (Time.time - judge.lastPressTime[lane]) / 0.25f);
                Color c = TrackBuilder.LaneColor(lane);
                var r = UIKit.R(lane == 0 ? 60 : 1660, 940, 200, 90);
                UIKit.Fill(r, new Color(c.r, c.g, c.b, 0.15f + 0.75f * k));
                GUI.Label(r, lane == 0 ? "LEFT\n← A F" : "RIGHT\n→ D J", UIKit.Center);
            }
        }

        // Judgement label: fully visible for 0.8 s, then fades out over 0.4 s
        float age = Time.time - popupTime;
        if (age < 1.2f)
        {
            var c = popupColor; c.a = age < 0.8f ? 1f : 1f - (age - 0.8f) / 0.4f;
            UIKit.Shadowed(UIKit.R(0, 360, 1920, 100), popupText, popupStyle, c);
            if (!string.IsNullOrEmpty(popupDetail)) UIKit.Shadowed(UIKit.R(0, 455, 1920, 40), popupDetail, UIKit.Center, new Color(1, 1, 1, c.a));
        }

        // Progress bar
        double lastTime = track.tiles.Count > 0 ? track.tiles[track.tiles.Count - 1].time : 1;
        float prog = Mathf.Clamp01((float)(pos / System.Math.Max(1, lastTime)));
        UIKit.Fill(new Rect(0, Screen.height - 10, Screen.width, 10), new Color(1, 1, 1, 0.1f));
        UIKit.Fill(new Rect(0, Screen.height - 10, Screen.width * prog, 10), UIKit.Magenta);
    }

    void DrawResults()
    {
        UIKit.Panel(UIKit.R(560, 120, 800, 840));
        UIKit.Shadowed(UIKit.R(560, 140, 800, 70), newHighScore ? "NEW HIGH SCORE!" : "RESULTS", titleCenter, newHighScore ? UIKit.Gold : UIKit.Cyan);
        UIKit.Shadowed(UIKit.R(560, 215, 800, 90), summary.score.ToString("N0"), UIKit.Big, Color.white);
        GUI.Label(UIKit.R(560, 300, 800, 40), $"{song.displayName}  •  {map.difficulty}  •  {map.mapType}", UIKit.Center);

        string[] lines =
        {
            $"Accuracy:   {summary.accuracy:F1} %",
            $"Perfect: {summary.perfect}    Good: {summary.good}    Miss: {summary.miss}",
            $"Max combo:   {summary.maxCombo}",
            $"Timing error:   {summary.meanErr:+0;-0} ms  ± {summary.stdErr:F0} ms",
            $"Average |error|:   {summary.meanAbsErr:F0} ms",
            $"Frame rate:   {summary.avgFps:F0} FPS   (1% low {summary.low1Fps:F0})",
        };
        for (int i = 0; i < lines.Length; i++) GUI.Label(UIKit.R(620, 370 + i * 56, 700, 50), lines[i], UIKit.Body);
        GUI.Label(UIKit.R(620, 715, 700, 60), $"Saved to Results/ (session {logger.SessionId})", UIKit.Small);

        if (GUI.Button(UIKit.R(620, 830, 330, 90), "RETRY", UIKit.ButtonOn)) StartGame();
        if (GUI.Button(UIKit.R(970, 830, 330, 90), "MENU", UIKit.Button)) ToMenu();
    }

    void DrawCalibration()
    {
        if (calibration.Running)
        {
            string phase = calibration.CurrentPhase == CalibrationMode.Phase.Verifying ? "CHECKING THE NEW OFFSET" : "CALIBRATION";
            UIKit.Shadowed(UIKit.R(0, 60, 1920, 90), phase, UIKit.Big, UIKit.Cyan);
            GUI.Label(UIKit.R(0, 160, 1920, 50), "Press SPACE exactly on every click you HEAR.  The first 4 clicks are practice.", UIKit.Center);
            GUI.Label(UIKit.R(0, 820, 1920, 50), $"Click {calibration.ClickIndex} / {CalibrationMode.Clicks}     Taps counted: {calibration.Count}", UIKit.Center);
            GUI.Label(UIKit.R(0, 1010, 1920, 40), "Esc: cancel", UIKit.Center);
            return;
        }

        UIKit.Panel(UIKit.R(510, 180, 900, 700));
        bool verify = calibration.LastWasVerify;
        UIKit.Shadowed(UIKit.R(510, 200, 900, 80), verify ? "CHECK RESULT" : "CALIBRATION RESULT", UIKit.Big, UIKit.Cyan);
        if (calibration.Count < 5)
        {
            GUI.Label(UIKit.R(560, 320, 800, 160), "Not enough taps were counted. Press SPACE on each click and try again.", UIKit.Body);
        }
        else if (!verify)
        {
            GUI.Label(UIKit.R(560, 310, 800, 50), $"Your latency:  {calibration.ResultMedianMs:+0;-0} ms   (median of {calibration.Count} taps)", UIKit.Body);
            GUI.Label(UIKit.R(560, 365, 800, 50), $"Average {calibration.ResultMeanMs:+0;-0} ms,  spread ± {calibration.ResultStdMs:F0} ms", UIKit.Body);
            GUI.Label(UIKit.R(560, 430, 800, 120), "Positive = you hear the sound later than the game plays it (speakers/headphones + keyboard delay). The game will shift its clock by this amount.", UIKit.Small);
            if (GUI.Button(UIKit.R(560, 600, 380, 90), "SAVE + CHECK", UIKit.ButtonOn)) { calibration.SaveResult(); calibration.Begin(conductor, true); }
            if (GUI.Button(UIKit.R(980, 600, 380, 90), "SAVE", UIKit.Button)) { calibration.SaveResult(); ToMenu(); }
        }
        else
        {
            GUI.Label(UIKit.R(560, 310, 800, 50), $"Remaining error:  {calibration.ResultMedianMs:+0;-0} ms  (median),  ± {calibration.ResultStdMs:F0} ms", UIKit.Body);
            GUI.Label(UIKit.R(560, 365, 800, 50), $"Saved offset:  {GameSettings.LatencyOffset * 1000f:+0;-0} ms", UIKit.Body);
            GUI.Label(UIKit.R(560, 430, 800, 120), "Close to 0 ms means the calibration worked. You can fine-tune it by keeping this result.", UIKit.Small);
            if (GUI.Button(UIKit.R(560, 600, 380, 90), "KEEP + MENU", UIKit.ButtonOn)) { calibration.SaveResult(); ToMenu(); }
            if (GUI.Button(UIKit.R(980, 600, 380, 90), "MENU", UIKit.Button)) ToMenu();
        }
        if (GUI.Button(UIKit.R(560, 720, 800, 80), "TRY AGAIN", UIKit.Button)) calibration.Begin(conductor, false);
    }

    void DrawSyncTest()
    {
        UIKit.Shadowed(UIKit.R(0, 40, 1920, 90), "SYNC TEST", UIKit.Big, UIKit.Cyan);
        GUI.Label(UIKit.R(0, 130, 1920, 50), "Left cube follows the AUDIO clock.  Right cube follows the FRAME clock (Time.deltaTime).", UIKit.Center);
        GUI.Label(UIKit.R(560, 700, 400, 40), "AUDIO CLOCK", UIKit.Center);
        GUI.Label(UIKit.R(960, 700, 400, 40), "FRAME CLOCK", UIKit.Center);

        UIKit.Panel(UIKit.R(460, 760, 1000, 230));
        GUI.Label(UIKit.R(500, 770, 920, 45), $"Time: {syncTest.Elapsed:F1} s      Lag spikes: {syncTest.Stalls}", UIKit.Body);
        GUI.Label(UIKit.R(500, 815, 920, 45), $"Frame clock drift:      {syncTest.FrameClockDriftMs:+0;-0} ms", UIKit.Body);
        GUI.Label(UIKit.R(500, 860, 920, 45), $"Raw audio clock drift:  {syncTest.RawDspDriftMs:+0;-0} ms", UIKit.Body);
        GUI.Label(UIKit.R(500, 905, 920, 45), $"Smoothed audio clock:   {syncTest.SmoothedDriftMs:+0;-0} ms", UIKit.Body);

        if (syncTest.Running)
            GUI.Label(UIKit.R(0, 1010, 1920, 40), "Esc: stop (the CSV is saved either way)", UIKit.Center);
        else
        {
            GUI.Label(UIKit.R(0, 200, 1920, 40), "Saved: " + syncTest.LastFile, UIKit.Center);
            if (GUI.Button(UIKit.R(810, 1000, 300, 70), "MENU", UIKit.ButtonOn)) ToMenu();
        }
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
