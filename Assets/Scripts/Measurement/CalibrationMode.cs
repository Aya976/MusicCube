using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

// CalibrationMode: measures this computer's audio + input latency.
// The game plays clicks at 100 BPM. The player presses SPACE on every click they hear.
// The median of (press time - click time) is the latency offset, saved for all songs.
// A second "verify" round with the new offset applied should give an error close to 0 ms.
public class CalibrationMode : MonoBehaviour
{
    public const float Bpm = 100f;
    public const int Clicks = 24;
    public const int WarmUpClicks = 4;          // first clicks are ignored (player finds the rhythm)
    const float FirstClick = 1.0f;              // seconds into the generated audio

    public enum Phase { Measuring, Verifying, Done }
    public Phase CurrentPhase { get; private set; }
    public bool Running { get; private set; }
    public float AppliedOffset { get; private set; }
    public float ResultMedianMs { get; private set; }
    public float ResultMeanMs { get; private set; }
    public float ResultStdMs { get; private set; }
    public int Count => errors.Count;
    public int ClickIndex { get; private set; }

    Conductor conductor;
    AudioClip clip;
    InputAction space;
    readonly List<double> errors = new List<double>();
    readonly Queue<double> presses = new Queue<double>();
    string sessionId;
    Transform flashCube;

    public void Begin(Conductor c, bool verify)
    {
        conductor = c;
        if (clip == null) clip = MakeClickTrack();
        if (space == null)
        {
            space = new InputAction("CalibTap", InputActionType.Button, "<Keyboard>/space");
            space.performed += ctx => { if (Running) presses.Enqueue(ctx.time); };
            space.Enable();
        }
        if (flashCube == null)
            flashCube = Visuals.Cube("Calibration Cube", null, new Vector3(0, 1.2f, 0), Vector3.one * 2f, UIKit.Cyan, 1f).transform;
        flashCube.gameObject.SetActive(true);

        CurrentPhase = verify ? Phase.Verifying : Phase.Measuring;
        AppliedOffset = verify ? GameSettings.LatencyOffset : 0f;
        conductor.latencyOffset = AppliedOffset;
        errors.Clear(); presses.Clear();
        sessionId = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        conductor.Play(clip, Bpm, FirstClick, 0.5);
        Running = true;
    }

    public void Cancel()
    {
        Running = false;
        if (conductor != null) conductor.Stop();
        if (flashCube != null) flashCube.gameObject.SetActive(false);
    }

    public void SaveResult() => GameSettings.LatencyOffset = AppliedOffset + ResultMedianMs / 1000f;

    void OnDestroy() { if (space != null) { space.Disable(); space.Dispose(); } }

    void Update()
    {
        if (!Running) return;
        double spb = 60.0 / Bpm;
        double pos = conductor.SongPosition;
        ClickIndex = Mathf.Clamp((int)System.Math.Floor(pos / spb) + 1, 0, Clicks);

        // Flash the cube on every click (as heard)
        if (flashCube != null)
        {
            double ph = pos / spb - System.Math.Floor(pos / spb);
            float k = pos >= 0 && pos < Clicks * spb ? Mathf.Pow(1f - (float)ph, 4f) : 0f;
            flashCube.localScale = Vector3.one * (2f + 0.6f * k);
            flashCube.rotation = Quaternion.Euler(15f, 30f + (float)pos * 20f, 0f);
            Visuals.SetColor(flashCube.GetComponent<Renderer>(), Color.Lerp(UIKit.Cyan * 0.5f, Color.white, k), 0.5f + 3f * k);
        }

        while (presses.Count > 0)
        {
            double p = conductor.GetSongPositionAtRealtime(presses.Dequeue());
            int k = (int)System.Math.Round(p / spb);
            double err = p - k * spb;
            if (k >= WarmUpClicks && k < Clicks && System.Math.Abs(err) < 0.25) errors.Add(err * 1000.0);
        }

        if (pos > Clicks * spb + 0.5) Finish();
    }

    void Finish()
    {
        Running = false;
        conductor.Stop();
        if (flashCube != null) flashCube.gameObject.SetActive(false);
        if (errors.Count == 0) { ResultMedianMs = ResultMeanMs = ResultStdMs = 0; CurrentPhase = Phase.Done; return; }

        var sorted = new List<double>(errors);
        sorted.Sort();
        ResultMedianMs = (float)(sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : 0.5 * (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]));
        SessionLogger.Stats(errors, out float mean, out float std, out _);
        ResultMeanMs = mean; ResultStdMs = std;

        // Log every tap for the paper (before/after calibration)
        string path = Path.Combine(SessionLogger.ResultsFolder, "calibration.csv");
        var inv = CultureInfo.InvariantCulture;
        if (!File.Exists(path)) File.WriteAllText(path, "session,player,phase,tap,error_ms,applied_offset_ms\n");
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < errors.Count; i++)
            sb.AppendLine(string.Format(inv, "{0},{1},{2},{3},{4:F2},{5:F1}", sessionId, GameSettings.PlayerName.Replace(",", " "),
                CurrentPhase == Phase.Verifying ? "verify" : "measure", i, errors[i], AppliedOffset * 1000f));
        File.AppendAllText(path, sb.ToString());
        lastPhase = CurrentPhase;
        CurrentPhase = Phase.Done;
    }

    Phase lastPhase;
    public bool LastWasVerify => lastPhase == Phase.Verifying;

    // Builds the click track in code: short 1.5 kHz "tick" every 0.6 s (100 BPM)
    static AudioClip MakeClickTrack()
    {
        int sr = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
        float length = FirstClick + Clicks * 60f / Bpm + 1f;
        int n = (int)(sr * length);
        var data = new float[n];
        for (int c = 0; c < Clicks; c++)
        {
            int start = (int)((FirstClick + c * 60f / Bpm) * sr);
            float freq = c % 4 == 0 ? 2000f : 1500f;    // accent every 4th click
            for (int i = 0; i < sr * 0.04f && start + i < n; i++)
            {
                float t = i / (float)sr;
                data[start + i] += 0.8f * Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 90f);
            }
        }
        var clip = AudioClip.Create("CalibrationClicks", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
