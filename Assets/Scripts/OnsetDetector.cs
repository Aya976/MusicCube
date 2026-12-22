using System;
using System.Collections.Generic;

// OnsetDetector: finds "onsets" (the moments a new sound starts, e.g. a drum hit) in audio.
// Method: spectral flux (Bello et al. 2005; Dixon 2006).
//   1. Cut the audio into short overlapping frames (1024 samples, step 512).
//   2. FFT each frame -> how much energy at each frequency.
//   3. Spectral flux = how much the energy INCREASED since the previous frame (sum over frequencies).
//      A drum hit = sudden increase = a peak in the flux.
//   4. Peak picking: a frame is an onset if its flux is a local maximum AND above an adaptive
//      threshold (local average + delta) AND far enough from the previous onset.
// Pure C# (no Unity), so it can be tested on its own.
public static class OnsetDetector
{
    public class Settings
    {
        public int frameSize = 1024;             // samples per FFT frame (power of 2)
        public int hopSize = 512;                // step between frames
        public float maxFrequencyHz = 0f;        // 0 = use all frequencies; e.g. 4000 = focus on drums/bass
        public float compression = 100f;         // log compression: log(1 + c * magnitude)
        public float thresholdWindowBefore = 0.10f; // seconds of past flux used for the local average
        public float thresholdWindowAfter = 0.03f;  // seconds of future flux used for the local average
        public float peakWindow = 0.03f;         // a peak must be the maximum within +/- this many seconds
        public float delta = 0.35f;              // how far above the local average a peak must be (in std units)
        public float minGapSeconds = 0.10f;      // minimum time between two onsets
        public float minBpm = 60f, maxBpm = 200f; // tempo search range for the BPM estimate
    }

    public class Onset
    {
        public double time;      // seconds from the start of the audio
        public float strength;   // normalised flux value at the onset
    }

    public class Result
    {
        public float[] flux;          // normalised onset strength per frame (z-score)
        public float[] threshold;     // adaptive threshold per frame
        public bool[] isOnset;        // true where an onset was picked
        public double[] frameTime;    // time (s) of the centre of each frame
        public List<Onset> onsets = new List<Onset>();
        public float estimatedBpm;    // tempo estimate from autocorrelation of the flux
    }

    public static Result Detect(float[] mono, int sampleRate, Settings s = null)
    {
        if (s == null) s = new Settings();
        int N = s.frameSize, H = s.hopSize;
        if ((N & (N - 1)) != 0) throw new ArgumentException("frameSize must be a power of 2");
        int frames = mono.Length >= N ? (mono.Length - N) / H + 1 : 0;

        var r = new Result
        {
            flux = new float[frames],
            threshold = new float[frames],
            isOnset = new bool[frames],
            frameTime = new double[frames]
        };
        if (frames < 3) return r;

        // Hann window
        var window = new float[N];
        for (int i = 0; i < N; i++) window[i] = 0.5f * (1f - (float)Math.Cos(2 * Math.PI * i / (N - 1)));

        int bins = N / 2 + 1;
        int maxBin = bins;
        if (s.maxFrequencyHz > 0) maxBin = Math.Min(bins, (int)(s.maxFrequencyHz * N / sampleRate) + 1);

        var re = new float[N];
        var im = new float[N];
        var prev = new float[maxBin];
        var cur = new float[maxBin];

        // 1-3: spectral flux per frame
        for (int f = 0; f < frames; f++)
        {
            int start = f * H;
            for (int i = 0; i < N; i++) { re[i] = mono[start + i] * window[i]; im[i] = 0f; }
            FFT(re, im);

            float sum = 0f;
            for (int k = 0; k < maxBin; k++)
            {
                float mag = (float)Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                cur[k] = (float)Math.Log(1.0 + s.compression * mag);
                float d = cur[k] - prev[k];
                if (d > 0) sum += d;           // only count increases (half-wave rectification)
            }
            if (f == 0) sum = 0f;              // no previous frame to compare with
            r.flux[f] = sum;
            var tmp = prev; prev = cur; cur = tmp;
            r.frameTime[f] = (start + N * 0.5) / sampleRate;
        }

        // Normalise flux to mean 0, standard deviation 1
        double mean = 0, var2 = 0;
        for (int f = 0; f < frames; f++) mean += r.flux[f];
        mean /= frames;
        for (int f = 0; f < frames; f++) var2 += (r.flux[f] - mean) * (r.flux[f] - mean);
        double std = Math.Sqrt(var2 / frames);
        if (std < 1e-9) std = 1;
        for (int f = 0; f < frames; f++) r.flux[f] = (float)((r.flux[f] - mean) / std);

        // 4: adaptive threshold + peak picking
        double frameDur = (double)H / sampleRate;
        int before = Math.Max(1, (int)Math.Round(s.thresholdWindowBefore / frameDur));
        int after = Math.Max(0, (int)Math.Round(s.thresholdWindowAfter / frameDur));
        int peakW = Math.Max(1, (int)Math.Round(s.peakWindow / frameDur));
        int minGap = Math.Max(1, (int)Math.Round(s.minGapSeconds / frameDur));
        int lastOnset = -minGap - 1;

        for (int f = 0; f < frames; f++)
        {
            int a = Math.Max(0, f - before), b = Math.Min(frames - 1, f + after);
            double local = 0;
            for (int i = a; i <= b; i++) local += r.flux[i];
            local /= (b - a + 1);
            r.threshold[f] = (float)(local + s.delta);

            if (r.flux[f] < r.threshold[f]) continue;

            bool isMax = true;
            int pa = Math.Max(0, f - peakW), pb = Math.Min(frames - 1, f + peakW);
            for (int i = pa; i <= pb; i++)
                if (r.flux[i] > r.flux[f]) { isMax = false; break; }
            if (!isMax) continue;
            if (f - lastOnset < minGap) continue;

            r.isOnset[f] = true;
            r.onsets.Add(new Onset { time = r.frameTime[f], strength = r.flux[f] });
            lastOnset = f;
        }

        r.estimatedBpm = EstimateBpm(r.flux, frameDur, s.minBpm, s.maxBpm);
        return r;
    }


    public class BeatGrid
    {
        public float bpm;             // estimated tempo
        public double firstBeatTime;  // time (s) of the first beat of the grid
        public float confidence;      // how much stronger the flux is on the grid than on average (>2 = clear beat)
    }

    // Beat grid estimate (tempo + phase) with a "comb" search:
    // for every candidate BPM and every possible phase, average the onset strength at the grid points.
    // The grid that lands on the most/strongest onsets wins. A mild preference for ~120 BPM avoids
    // choosing half or double the real tempo. Coarse search (0.1 BPM) then fine search (0.01 BPM).
    public static BeatGrid EstimateBeatGrid(Result r, float minBpm = 70f, float maxBpm = 180f)
    {
        var grid = new BeatGrid();
        int n = r.flux.Length;
        if (n < 10) return grid;
        double fd = r.frameTime[1] - r.frameTime[0];
        var pos = new float[n];
        double mean = 0;
        for (int i = 0; i < n; i++) { pos[i] = Math.Max(0f, r.flux[i]); mean += pos[i]; }
        mean /= n;
        if (mean <= 0) return grid;

        double bestScore = -1, bestBpm = 0, bestPhase = 0, bestRaw = 0;
        Action<double, double, double> search = (lo, hi, step) =>
        {
            for (double bpm = lo; bpm <= hi + 1e-9; bpm += step)
            {
                double per = 60.0 / bpm / fd;                 // beat period in frames
                int beats = (int)((n - 1) / per);
                if (beats < 4) continue;
                double prior = Math.Exp(-0.5 * Math.Pow(Math.Log(bpm / 120.0, 2) / 1.0, 2));
                for (double ph = 0; ph < per; ph += 0.5)
                {
                    double sum = 0;
                    for (int k = 0; k < beats; k++)
                    {
                        int idx = (int)(ph + k * per + 0.5);
                        if (idx >= n) break;
                        sum += pos[idx];
                    }
                    double raw = sum / beats;
                    double score = raw * prior;
                    if (score > bestScore) { bestScore = score; bestBpm = bpm; bestPhase = ph; bestRaw = raw; }
                }
            }
        };
        search(minBpm, maxBpm, 0.1);
        double c = bestBpm;
        search(Math.Max(minBpm, c - 0.15), Math.Min(maxBpm, c + 0.15), 0.01);

        grid.bpm = (float)Math.Round(bestBpm, 2);
        grid.firstBeatTime = r.frameTime[0] + bestPhase * fd;
        grid.confidence = (float)(bestRaw / mean);
        return grid;
    }

    // Tempo estimate: the flux repeats every beat, so its autocorrelation peaks at the beat period.
    static float EstimateBpm(float[] flux, double frameDur, float minBpm, float maxBpm)
    {
        int n = flux.Length;
        var pos = new float[n];
        for (int i = 0; i < n; i++) pos[i] = Math.Max(0f, flux[i]);

        int minLag = Math.Max(1, (int)Math.Floor(60.0 / (maxBpm * frameDur)));
        int maxLag = Math.Min(n - 1, (int)Math.Ceiling(60.0 / (minBpm * frameDur)));
        if (maxLag <= minLag) return 0f;

        var ac = new double[maxLag + 2];
        for (int lag = minLag - 1; lag <= maxLag + 1 && lag < n; lag++)
        {
            if (lag < 1) continue;
            double sum = 0;
            for (int i = 0; i + lag < n; i++) sum += pos[i] * pos[i + lag];
            ac[lag] = sum / (n - lag);
        }

        int best = minLag;
        for (int lag = minLag; lag <= maxLag; lag++) if (ac[lag] > ac[best]) best = lag;

        // Parabolic interpolation around the best lag for a finer estimate
        double refined = best;
        if (best > 1 && best + 1 < ac.Length)
        {
            double y0 = ac[best - 1], y1 = ac[best], y2 = ac[best + 1];
            double denom = y0 - 2 * y1 + y2;
            if (Math.Abs(denom) > 1e-12) refined = best + 0.5 * (y0 - y2) / denom;
        }
        return (float)(60.0 / (refined * frameDur));
    }

    // In-place iterative radix-2 FFT
    static void FFT(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                float t = re[i]; re[i] = re[j]; re[j] = t;
                t = im[i]; im[i] = im[j]; im[j] = t;
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            float wRe = (float)Math.Cos(ang), wIm = (float)Math.Sin(ang);
            int half = len >> 1;
            for (int i = 0; i < n; i += len)
            {
                float cr = 1f, ci = 0f;
                for (int k = 0; k < half; k++)
                {
                    int a = i + k, b = a + half;
                    float tr = re[b] * cr - im[b] * ci;
                    float ti = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - tr; im[b] = im[a] - ti;
                    re[a] += tr; im[a] += ti;
                    float ncr = cr * wRe - ci * wIm;
                    ci = cr * wIm + ci * wRe;
                    cr = ncr;
                }
            }
        }
    }
}
