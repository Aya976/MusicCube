using System.Globalization;
using System.IO;
using System.Threading;
using UnityEngine;

// SyncTest: shows WHY the game uses the audio clock (the "sync drift" experiment for the paper).
// It plays a song and, every frame, records three clocks against the true playback position:
//   frame clock   - adds up Time.deltaTime each frame (what a simple game would do)
//   raw dsp clock - AudioSettings.dspTime, steps once per audio buffer
//   smoothed clock - the Conductor's clock (dspTime smoothed with the real-time clock)
//   audio samples  - AudioSource.timeSamples: where the audio playback actually is (reference)
// Optional "stalls" freeze the game for 0.5 s every 10 s, like a lag spike. The frame clock
// cannot see the lost time (Unity caps Time.deltaTime), so it falls behind; the audio clocks do not.
// Two cubes flash on the beat: left = audio clock, right = frame clock. After a stall the right one is late.
public class SyncTest : MonoBehaviour
{
    public bool injectStalls = true;
    public float stallSeconds = 0.5f;
    public float stallEvery = 10f;
    public float maxDuration = 180f;

    public bool Running { get; private set; }
    public double Elapsed { get; private set; }
    public double FrameClockDriftMs { get; private set; }
    public double SmoothedDriftMs { get; private set; }
    public double RawDspDriftMs { get; private set; }
    public int Stalls { get; private set; }
    public string LastFile { get; private set; }

    Conductor conductor;
    StreamWriter log;
    bool started;
    double frameClock;     // seconds since the audio started, by adding up Time.deltaTime
    double nextStall;
    int frame;
    Transform cubeAudio, cubeFrame;
    float bpm, offset;

    public void Begin(Conductor c, AudioClip clip, float songBpm, float firstBeatOffset)
    {
        conductor = c; bpm = songBpm; offset = firstBeatOffset;
        conductor.latencyOffset = 0f;
        conductor.Play(clip, songBpm, firstBeatOffset, 1.0);
        started = false; frameClock = 0; frame = 0; Stalls = 0; nextStall = stallEvery; Elapsed = 0;

        string id = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        LastFile = Path.Combine(SessionLogger.ResultsFolder, $"sync_test_{id}.csv");
        log = new StreamWriter(LastFile);
        log.WriteLine($"# song={clip.name} bpm={songBpm} stalls={(injectStalls ? 1 : 0)} stall_s={stallSeconds} maxDeltaTime={Time.maximumDeltaTime}");
        log.WriteLine("frame,realtime_s,delta_ms,audio_samples_s,frame_clock_s,raw_dsp_s,smoothed_s,frame_drift_ms,raw_dsp_drift_ms,smoothed_drift_ms,stall");

        if (cubeAudio == null)
        {
            cubeAudio = Visuals.Cube("Audio-clock cube", null, new Vector3(-2.2f, 1.2f, 0), Vector3.one * 1.6f, UIKit.Cyan, 1f).transform;
            cubeFrame = Visuals.Cube("Frame-clock cube", null, new Vector3(2.2f, 1.2f, 0), Vector3.one * 1.6f, UIKit.Magenta, 1f).transform;
        }
        cubeAudio.gameObject.SetActive(true); cubeFrame.gameObject.SetActive(true);
        Running = true;
    }

    public void Stop()
    {
        if (!Running) return;
        Running = false;
        conductor.Stop();
        if (log != null) { log.Close(); log = null; }
        if (cubeAudio != null) { cubeAudio.gameObject.SetActive(false); cubeFrame.gameObject.SetActive(false); }
    }

    void OnDestroy() { if (log != null) log.Close(); }

    void Update()
    {
        if (!Running) return;
        var src = conductor.Source;
        double dsp = AudioSettings.dspTime;
        double rawFile = dsp - conductor.ScheduledStartDsp;               // seconds since audio start (raw dsp)
        if (rawFile < 0) return;                                          // not started yet

        if (!started) { started = true; frameClock = rawFile; }           // fair start: same moment
        else frameClock += Time.deltaTime;

        double samples = src.isPlaying ? src.timeSamples / (double)src.clip.frequency : rawFile;
        double smoothed = conductor.AudioFileTime;                       // latencyOffset = 0 here
        bool stall = false;

        FrameClockDriftMs = (frameClock - samples) * 1000.0;
        RawDspDriftMs = (rawFile - samples) * 1000.0;
        SmoothedDriftMs = (smoothed - samples) * 1000.0;
        Elapsed = samples;

        if (injectStalls && samples >= nextStall)
        {
            nextStall += stallEvery;
            Stalls++;
            stall = true;
        }

        log.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:F5},{2:F3},{3:F5},{4:F5},{5:F5},{6:F5},{7:F2},{8:F2},{9:F2},{10}",
            frame++, Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime * 1000f, samples, frameClock, rawFile, smoothed,
            FrameClockDriftMs, RawDspDriftMs, SmoothedDriftMs, stall ? 1 : 0));

        // Beat cubes: left uses the audio clock, right uses the frame clock
        double spb = 60.0 / bpm;
        Pulse(cubeAudio, (smoothed - offset) / spb, UIKit.Cyan);
        Pulse(cubeFrame, (frameClock - offset) / spb, UIKit.Magenta);

        if (stall) Thread.Sleep((int)(stallSeconds * 1000));               // simulated lag spike
        if (samples >= maxDuration || (!src.isPlaying && rawFile > 1.0)) Stop();
    }

    static void Pulse(Transform t, double beats, Color c)
    {
        if (beats < 0) return;
        float ph = (float)(beats - System.Math.Floor(beats));
        float k = Mathf.Pow(1f - ph, 4f);
        t.localScale = Vector3.one * (1.6f + 0.6f * k);
        Visuals.SetColor(t.GetComponent<Renderer>(), Color.Lerp(c * 0.4f, Color.white, k), 0.5f + 3f * k);
    }
}
