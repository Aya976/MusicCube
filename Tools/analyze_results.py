"""
analyze_results.py - turns the CSV files in Results/ into tables and figures for the paper.

Usage (from the MusicCube project folder):
    pip install numpy matplotlib
    python Tools/analyze_results.py            # reads ./Results, writes ./Results/figures + summary
    python Tools/analyze_results.py PATH       # another Results folder

Outputs:
    Results/figures/*.png        figures for the paper and slides
    Results/summary.md           all numbers in readable tables
    Results/paper_tables.tex     the same tables in LaTeX (IEEE paper)
"""
import csv, glob, json, os, sys, math
from collections import defaultdict
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

RES = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else "Results")
FIG = os.path.join(RES, "figures")
os.makedirs(FIG, exist_ok=True)
PROJECT = os.path.dirname(RES)
SETTINGS = os.path.join(PROJECT, "Assets", "Resources", "Songs", "song_settings.json")

# Published tempos of the songs (from incompetech.com), used to check the BPM estimator.
PUBLISHED_BPM = {"Intuit": 91, "Carefree": 96, "Airport_Lounge": 130, "Click_Track_120": 120}

plt.rcParams.update({"figure.dpi": 150, "font.size": 9, "axes.grid": True, "grid.alpha": 0.3})
md, tex = [], []


# Results from other laptops: put each laptop's Results folder INSIDE this one,
# e.g. Results/laptop2/ - its hits.csv, sessions.csv, calibration.csv and frames/ are merged automatically.
SOURCES = [RES] + sorted(d for d in glob.glob(os.path.join(RES, "*"))
                        if os.path.isdir(d) and os.path.basename(d) not in ("figures", "frames"))


def read(name):
    rows = []
    for src in SOURCES:
        p = os.path.join(src, name)
        if not os.path.exists(p):
            continue
        with open(p, newline="", encoding="utf-8") as f:
            rows += list(csv.DictReader(line for line in f if not line.startswith("#")))
    return rows


def frames_file(session):
    for src in SOURCES:
        p = os.path.join(src, "frames", f"frames_{session}.csv")
        if os.path.exists(p):
            return p
    return None


def num(x, default=float("nan")):
    try:
        return float(x)
    except (TypeError, ValueError):
        return default


def table(title, header, rows, label):
    md.append(f"\n## {title}\n")
    md.append("| " + " | ".join(header) + " |")
    md.append("|" + "---|" * len(header))
    for r in rows:
        md.append("| " + " | ".join(str(c) for c in r) + " |")
    tex.append(f"% {title}\n\\begin{{table}}[t]\n\\centering\n\\caption{{{title}}}\n\\label{{{label}}}\n"
               f"\\begin{{tabular}}{{{'l' + 'c' * (len(header) - 1)}}}\n\\hline\n" + " & ".join(header) + " \\\\\n\\hline")
    for r in rows:
        tex.append(" & ".join(str(c).replace("%", "\\%").replace("_", "\\_") for c in r) + " \\\\")
    tex.append("\\hline\n\\end{tabular}\n\\end{table}\n")


def save(fig, name):
    fig.tight_layout()
    fig.savefig(os.path.join(FIG, name))
    plt.close(fig)
    print("  figure:", name)


# ----------------------------------------------------------------- 1. gameplay sessions
sessions = [s for s in read("sessions.csv") if s.get("completed") == "1"]
hits = read("hits.csv")
completed_ids = {s["session"] for s in sessions}
hits = [h for h in hits if h["session"] in completed_ids]
print(f"Reading: {', '.join(os.path.relpath(x, RES) for x in SOURCES)}")
print(f"{len(sessions)} completed sessions, {len(hits)} tiles")

if hits:
    pressed = [h for h in hits if h["error_ms"] not in ("", None) and h["judgment"] != "Miss"]
    err = np.array([num(h["error_ms"]) for h in pressed])
    ferr = np.array([num(h["frame_error_ms"]) for h in pressed])

    # Timing error histogram
    fig, ax = plt.subplots(figsize=(3.5, 2.4))
    ax.hist(err, bins=np.arange(-110, 112, 5), color="#5B4BC4", alpha=0.85)
    for x in (-100, -50, 50, 100):
        ax.axvline(x, color="gray", ls="--", lw=0.8)
    ax.set_xlabel("Timing error (ms)  [negative = early]")
    ax.set_ylabel("Hits")
    ax.set_title(f"Timing error (n={len(err)}, mean {err.mean():+.1f} ms, SD {err.std(ddof=1):.1f} ms)")
    save(fig, "timing_error_hist.png")

    # Per song x difficulty x map type
    groups = defaultdict(list)
    for h in hits:
        groups[(h["song"], h["difficulty"], h["map_type"])].append(h)
    rows = []
    for key in sorted(groups):
        g = groups[key]
        n = len(g)
        p = sum(1 for h in g if h["judgment"] == "Perfect")
        gd = sum(1 for h in g if h["judgment"] == "Good")
        m = n - p - gd
        e = np.array([num(h["error_ms"]) for h in g if h["error_ms"] and h["judgment"] != "Miss"])
        acc = 100 * (p + 0.5 * gd) / n
        players = len({h["player"] for h in g})
        rows.append([key[0], key[1], key[2], players, n, f"{100*p/n:.1f}", f"{100*gd/n:.1f}", f"{100*m/n:.1f}", f"{acc:.1f}",
                     f"{e.mean():+.1f}" if len(e) else "-", f"{e.std(ddof=1):.1f}" if len(e) > 1 else "-",
                     f"{np.abs(e).mean():.1f}" if len(e) else "-"])
    table("Hit accuracy and timing error per song, difficulty and beatmap type",
          ["Song", "Diff.", "Map", "Players", "Tiles", "Perfect %", "Good %", "Miss %", "Acc. %", "Mean err (ms)", "SD (ms)", "Mean |err| (ms)"],
          rows, "tab:accuracy")

    # Accuracy bar chart
    fig, ax = plt.subplots(figsize=(3.5, 2.4))
    labels = [f"{r[0][:10]}\n{r[1]}/{r[2]}" for r in rows]
    ax.bar(range(len(rows)), [float(r[8]) for r in rows], color=["#3FA9F5" if r[2] == "Grid" else "#E84FC0" for r in rows])
    ax.set_xticks(range(len(rows)))
    ax.set_xticklabels(labels, fontsize=6, rotation=45, ha="right")
    ax.set_ylabel("Accuracy (%)")
    ax.set_ylim(0, 100)
    ax.set_title("Accuracy per song (blue = Grid, pink = Auto)")
    save(fig, "accuracy_by_song.png")

    # Event timestamp vs frame-based timing
    ok = ~np.isnan(ferr)
    if ok.sum() > 1:
        diff = ferr[ok] - err[ok]
        table("Input timing: event timestamps vs. frame-based polling",
              ["Method", "Mean err (ms)", "SD (ms)", "Mean |err| (ms)"],
              [["Event timestamp (ours)", f"{err[ok].mean():+.1f}", f"{err[ok].std(ddof=1):.1f}", f"{np.abs(err[ok]).mean():.1f}"],
               ["Frame-based", f"{ferr[ok].mean():+.1f}", f"{ferr[ok].std(ddof=1):.1f}", f"{np.abs(ferr[ok]).mean():.1f}"],
               ["Difference (frame - event)", f"{diff.mean():+.1f}", f"{diff.std(ddof=1):.1f}", "-"]],
              "tab:input")

# ----------------------------------------------------------------- 2. frame rate
if sessions:
    rows = []
    by_dev = defaultdict(list)
    for s in sessions:
        by_dev[(s["device"], s["gpu"])].append(s)
    for (cpu, gpu), ss in by_dev.items():
        avg = np.array([num(s["avg_fps"]) for s in ss])
        low = np.array([num(s["low1_fps"]) for s in ss])
        rows.append([cpu[:30], gpu[:30], len(ss), f"{avg.mean():.1f}", f"{avg.min():.1f}", f"{low.mean():.1f}"])
    table("Frame rate per computer", ["CPU", "GPU", "Sessions", "Avg FPS", "Min avg FPS", "1% low FPS"], rows, "tab:fps")

    # Frame-time distribution of all sessions
    fts = []
    for s in sessions:
        p = frames_file(s["session"])
        if p:
            with open(p, newline="") as f:
                fts += [num(r["delta_ms"]) for i, r in enumerate(csv.DictReader(f)) if i > 0]
    if fts:
        fts = np.array(fts)
        fig, ax = plt.subplots(figsize=(3.5, 2.2))
        ax.hist(np.clip(fts, 0, 50), bins=100, color="#3FA9F5")
        ax.set_xlabel("Frame time (ms)")
        ax.set_ylabel("Frames")
        ax.set_title(f"Frame times (median {np.median(fts):.1f} ms, 99th pct {np.percentile(fts, 99):.1f} ms)")
        save(fig, "frame_times.png")

# ----------------------------------------------------------------- 3. calibration
cal = read("calibration.csv")
if cal:
    meas = np.array([num(r["error_ms"]) for r in cal if r["phase"] == "measure"])
    ver = np.array([num(r["error_ms"]) for r in cal if r["phase"] == "verify"])
    rows = []
    for name, v in (("Before calibration", meas), ("After calibration", ver)):
        if len(v):
            rows.append([name, len(v), f"{np.median(v):+.1f}", f"{v.mean():+.1f}", f"{v.std(ddof=1) if len(v) > 1 else 0:.1f}"])
    table("Calibration: tap error before and after applying the latency offset",
          ["Condition", "Taps", "Median (ms)", "Mean (ms)", "SD (ms)"], rows, "tab:calibration")
    if len(meas) and len(ver):
        fig, ax = plt.subplots(figsize=(3.5, 2.2))
        try:
            ax.boxplot([meas, ver], orientation="horizontal")
        except TypeError:
            ax.boxplot([meas, ver], vert=False)
        ax.set_yticks([1, 2])
        ax.set_yticklabels(["Before", "After"])
        ax.axvline(0, color="gray", ls="--", lw=0.8)
        ax.set_xlabel("Tap error (ms)")
        ax.set_title("Calibration effect")
        save(fig, "calibration.png")

# ----------------------------------------------------------------- 4. sync drift test
for p in sorted(q for src in SOURCES for q in glob.glob(os.path.join(src, "sync_test_*.csv"))):
    with open(p, newline="") as f:
        lines = f.readlines()
    meta = lines[0].strip("# \n") if lines and lines[0].startswith("#") else ""
    rows = list(csv.DictReader(l for l in lines if not l.startswith("#")))
    if len(rows) < 10:
        continue
    t = np.array([num(r["audio_samples_s"]) for r in rows])
    fd = np.array([num(r["frame_drift_ms"]) for r in rows])
    rd = np.array([num(r["raw_dsp_drift_ms"]) for r in rows])
    sd = np.array([num(r["smoothed_drift_ms"]) for r in rows])
    # remove the constant output-buffer offset so only DRIFT is shown
    for a in (fd, rd, sd):
        a -= np.median(a[: max(5, len(a) // 20)])
    fig, ax = plt.subplots(figsize=(3.5, 2.3))
    ax.plot(t, fd, label="Frame clock (Time.deltaTime)", color="#E84FC0")
    ax.plot(t, rd, label="Raw audio clock (dspTime)", color="#999999", lw=0.7)
    ax.plot(t, sd, label="Smoothed audio clock (ours)", color="#3FA9F5")
    ax.set_xlabel("Song time (s)")
    ax.set_ylabel("Drift vs. playback (ms)")
    ax.set_title("Clock drift: " + (meta.split()[0] if meta else ""), fontsize=8)
    ax.legend(fontsize=6)
    name = os.path.basename(p).replace(".csv", ".png")
    save(fig, name)
    stalls = sum(1 for r in rows if r["stall"] == "1")
    # Smoothness: how much each clock's step differs from the real time that passed (ms), lag-spike frames excluded
    rt = np.array([num(r["realtime_s"]) for r in rows])
    st = np.array([r["stall"] == "1" for r in rows])
    clocks = {"frame": "frame_clock_s", "raw": "raw_dsp_s", "smoothed": "smoothed_s"}
    jit = {}
    ok = (~st[1:]) & (~st[:-1]) & (np.diff(rt) < 0.1)
    for k, col in clocks.items():
        c = np.array([num(r[col]) for r in rows])
        jit[k] = 1000 * np.std((np.diff(c) - np.diff(rt))[ok])
    raw_c = np.array([num(r["raw_dsp_s"]) for r in rows])
    steps = np.diff(raw_c)[np.diff(raw_c) > 1e-6]
    sm_abs = np.array([num(r["smoothed_drift_ms"]) for r in rows])
    table(f"Clock comparison ({os.path.basename(p)}: {meta})",
          ["Clock", "Drift at end (ms)", "Step jitter SD (ms)"],
          [["Frame clock (sum of Time.deltaTime)", f"{fd[-1]:+.0f}", f"{jit['frame']:.2f}"],
           ["Raw audio clock (dspTime)", f"{rd[-1]:+.1f}", f"{jit['raw']:.2f}"],
           ["Smoothed audio clock (ours)", f"{sd[-1]:+.1f}", f"{jit['smoothed']:.2f}"]],
          "tab:sync")
    md.append(f"\nLag spikes: {stalls}; frames: {len(rows)}; dspTime update step (median): {1000*np.median(steps):.1f} ms; "
              f"smoothed clock vs playback position: mean {sm_abs.mean():+.1f} ms, SD {sm_abs.std():.1f} ms.")

# ----------------------------------------------------------------- 5. beat detection
analysis = read("song_analysis.csv")
if analysis:
    rows = []
    for a in analysis:
        pub = PUBLISHED_BPM.get(a["song"])
        rows.append([a["song"], pub if pub else "-", a["estimated_bpm"], a.get("autocorr_bpm", "-"), a["estimated_offset_s"], a["confidence"],
                     a["onsets"], a["analysis_ms"]])
    table("Tempo estimation: published BPM vs. our comb-filter estimate vs. plain autocorrelation",
          ["Song", "Published BPM", "Comb BPM (ours)", "Autocorr. BPM", "First beat (s)", "Confidence", "Onsets", "Time (ms)"],
          rows, "tab:tempo")

    rows = []
    for a in analysis:
        p = os.path.join(RES, f"onsets_{a['song']}.csv")
        if not os.path.exists(p):
            continue
        with open(p, newline="") as f:
            fr = list(csv.DictReader(f))
        on = np.array([num(r["time_s"]) for r in fr if r["is_onset"] == "1"])
        bpm, off, length = num(a["used_bpm"]), num(a["used_offset_s"]), num(a["length_s"])
        spb = 60.0 / bpm
        beats = np.arange(off, length - 0.5, spb)
        beats = beats[beats > 0.5]
        tol = 0.05
        if len(on) == 0 or len(beats) == 0:
            continue
        d_beat = np.array([np.min(np.abs(on - b)) for b in beats])
        recall = np.mean(d_beat <= tol)
        halves = np.arange(off, length - 0.5, spb / 2)
        d_on = np.array([np.min(np.abs(halves - o)) for o in on])
        precision = np.mean(d_on <= tol)
        f1 = 2 * precision * recall / max(1e-9, precision + recall)
        matched = d_beat[d_beat <= tol]
        rows.append([a["song"], len(beats), len(on), f"{100*recall:.1f}", f"{100*precision:.1f}", f"{100*f1:.1f}",
                     f"{1000*np.mean(matched):.1f}" if len(matched) else "-"])

        # Example figure: flux, threshold and onsets for 8 s
        t = np.array([num(r["time_s"]) for r in fr])
        sel = (t > off + 8 * spb) & (t < off + 8 * spb + 8)
        if sel.sum() > 10:
            fig, ax = plt.subplots(figsize=(3.5, 2.0))
            ax.plot(t[sel], [num(r["flux"]) for r, s in zip(fr, sel) if s], lw=0.8, label="Spectral flux", color="#5B4BC4")
            ax.plot(t[sel], [num(r["threshold"]) for r, s in zip(fr, sel) if s], lw=0.8, ls="--", label="Adaptive threshold", color="gray")
            o = on[(on > t[sel][0]) & (on < t[sel][-1])]
            ax.plot(o, np.interp(o, t, [num(r["flux"]) for r in fr]), "o", ms=3, color="#E84FC0", label="Onsets")
            for b in beats[(beats > t[sel][0]) & (beats < t[sel][-1])]:
                ax.axvline(b, color="#3FA9F5", lw=0.5, alpha=0.6)
            ax.set_xlabel("Time (s)")
            ax.set_ylabel("Flux (z-score)")
            ax.set_title(f"Onset detection: {a['song']} (blue lines = beat grid)", fontsize=8)
            ax.legend(fontsize=6, loc="upper right")
            save(fig, f"onsets_{a['song']}.png")
    if rows:
        table("Onset detection against the beat grid (tolerance ±50 ms). Recall = beats found; precision = onsets on the half-beat grid",
              ["Song", "Beats", "Onsets", "Recall %", "Precision %", "F-measure %", "Mean |offset| (ms)"], rows, "tab:onsets")

# ----------------------------------------------------------------- write
with open(os.path.join(RES, "summary.md"), "w", encoding="utf-8") as f:
    f.write("# MusicCube results summary\n\nGenerated by Tools/analyze_results.py\n" + "\n".join(md) + "\n")
with open(os.path.join(RES, "paper_tables.tex"), "w", encoding="utf-8") as f:
    f.write("\n".join(tex))
print("Wrote", os.path.join(RES, "summary.md"), "and paper_tables.tex")
