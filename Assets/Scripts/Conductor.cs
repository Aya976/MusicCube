using System;
using UnityEngine;

// Conductor: the game's master clock.
// It tells every other script "where we are in the song" (in seconds and in beats).
//
// Key ideas (explained in the paper):
//  1. It uses the AUDIO clock (AudioSettings.dspTime), not the frame clock (Time.time),
//     so the game stays locked to the music even if the frame rate changes or the game stutters.
//  2. The song is started with PlayScheduled at an exact moment on the audio clock.
//  3. dspTime only moves forward once per audio buffer (every ~10-20 ms), which makes motion jittery.
//     We SMOOTH it: between two dspTime updates we extrapolate with the high-resolution real-time clock.
//  4. A calibration value (latencyOffset) shifts the clock so it matches what the player actually HEARS.
//  5. GetSongPositionAtRealtime() converts the exact time of a key-press event into song time,
//     so input timing is not rounded to the frame.
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(AudioSource))]
public class Conductor : MonoBehaviour
{
    public static Conductor Instance { get; private set; }

    [Header("Song settings")]
    [Tooltip("Beats per minute of the song.")]
    public float bpm = 120f;

    [Tooltip("Seconds from the start of the audio file to the first beat (beat 0).")]
    public float firstBeatOffset = 0f;

    [Tooltip("Wait this many seconds before the song starts, so everything is loaded.")]
    public float startDelay = 1f;

    [Tooltip("Start the song automatically when the scene starts (used by the test scene). The game turns this off and calls Play().")]
    public bool autoPlayOnStart = true;

    [Header("Calibration")]
    [Tooltip("Audio/input latency of this computer in seconds. Set by the calibration screen.")]
    public float latencyOffset = 0f;

    [Header("Clock")]
    [Tooltip("Smooth the audio clock between audio-buffer updates (recommended).")]
    public bool smoothClock = true;

    [Header("Debug")]
    [Tooltip("Print a line in the Console on every beat.")]
    public bool logBeats = true;

    // ---- Values other scripts read ----
    public float SecondsPerBeat { get; private set; }       // e.g. 0.5 s at 120 BPM
    public double SongPosition { get; private set; }         // seconds since beat 0, as HEARD by the player
    public double SongPositionInBeats { get; private set; }  // same, counted in beats
    public double RawDspPosition { get; private set; }       // unsmoothed, uncalibrated position (for the sync test)
    public int CurrentBeat { get; private set; } = -1;       // last whole beat reached
    public bool IsPlaying { get; private set; }
    public bool StoppedEarly { get; private set; }               // audio stopped before the end of the clip
    public AudioClip Clip => audioSource != null ? audioSource.clip : null;
    public AudioSource Source => audioSource;
    public double ScheduledStartDsp => songStartDspTime;

    /// Position inside the audio FILE (seconds from its start), as heard.
    public double AudioFileTime => SongPosition + firstBeatOffset;

    // Fires once for every new whole beat
    public event Action<int> OnBeat;

    AudioSource audioSource;
    double songStartDspTime;
    double lastDsp = -1;          // last dspTime value we saw
    double lastDspRealtime;       // real time when we saw it change
    double lastSmoothedDsp;       // to keep the smoothed clock monotonic

    void Awake()
    {
        Instance = this;
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        SecondsPerBeat = 60f / Mathf.Max(1f, bpm);
    }

    void Start()
    {
        if (autoPlayOnStart) Play(audioSource.clip, bpm, firstBeatOffset, startDelay);
    }

    /// Start a song. delay = seconds to wait before the audio starts.
    public void Play(AudioClip clip, float newBpm, float newFirstBeatOffset, double delay)
    {
        if (clip != null) audioSource.clip = clip;
        bpm = newBpm;
        firstBeatOffset = newFirstBeatOffset;
        SecondsPerBeat = 60f / Mathf.Max(1f, bpm);
        CurrentBeat = -1;

        audioSource.Stop();
        songStartDspTime = AudioSettings.dspTime + Math.Max(0.1, delay);
        audioSource.PlayScheduled(songStartDspTime);

        lastDsp = -1;
        lastSmoothedDsp = double.NegativeInfinity;
        StoppedEarly = false;
        IsPlaying = true;
        UpdateClock();
    }

    public void Stop()
    {
        audioSource.Stop();
        IsPlaying = false;
    }

    void Update()
    {
        if (!IsPlaying) return;
        UpdateClock();

        // Fire OnBeat once for every new whole beat (also catches up if a frame was slow)
        int beat = (int)Math.Floor(SongPositionInBeats);
        while (CurrentBeat < beat)
        {
            CurrentBeat++;
            if (CurrentBeat >= 0)
            {
                if (logBeats)
                    Debug.Log($"Beat {CurrentBeat}  |  song time {SongPosition:F3} s  |  expected {CurrentBeat * SecondsPerBeat:F3} s");
                OnBeat?.Invoke(CurrentBeat);
            }
        }

        // Song finished (audio stopped after it had started)
        double fileTime = AudioSettings.dspTime - songStartDspTime;
        if (fileTime > 0.5 && !audioSource.isPlaying)
        {
            IsPlaying = false;
            StoppedEarly = audioSource.clip != null && fileTime < audioSource.clip.length - 0.5;
            if (StoppedEarly) Debug.LogWarning($"Audio stopped at {fileTime:F1} s, before the end of the song ({audioSource.clip.length:F1} s).");
            else if (logBeats) Debug.Log("Song finished.");
        }
    }

    void UpdateClock()
    {
        double dsp = AudioSettings.dspTime;
        double now = Time.realtimeSinceStartupAsDouble;

        // Re-anchor every time the audio clock moves
        if (dsp != lastDsp) { lastDsp = dsp; lastDspRealtime = now; }

        RawDspPosition = dsp - songStartDspTime - firstBeatOffset;
        SongPosition = PositionFromDsp(SmoothedDsp(now));
        SongPositionInBeats = SongPosition / SecondsPerBeat;
    }

    double SmoothedDsp(double realtime)
    {
        if (!smoothClock) return lastDsp;
        double s = lastDsp + (realtime - lastDspRealtime);
        if (s < lastSmoothedDsp) s = lastSmoothedDsp;       // never go backwards
        lastSmoothedDsp = s;
        return s;
    }

    double PositionFromDsp(double dsp) => dsp - songStartDspTime - firstBeatOffset - latencyOffset;

    /// Song position (seconds since beat 0, as heard) at an exact real-time moment,
    /// e.g. the timestamp of a key-press event (InputAction.CallbackContext.time).
    public double GetSongPositionAtRealtime(double realtime)
    {
        double dsp = smoothClock ? lastDsp + (realtime - lastDspRealtime) : lastDsp;
        return PositionFromDsp(dsp);
    }

    /// Convert a beat number to its time in seconds since beat 0
    public double BeatToTime(double beat) => beat * SecondsPerBeat;
}
