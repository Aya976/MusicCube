# MusicCube – Interactive 3D Rhythm Game

Multimedia & Virtual Reality – Final Project (Track A, Topic 01: *Music Cube: Interactive Rhythm Game*)
Academic year 2026–2027 · Supervisor: Prof. Omar Fahmy
Computer Engineering Department, College of Engineering, Arab Academy for Science, Technology and Maritime Transport (AASTMT), Cairo, Egypt

**Team:** Aya Ashraf (221005818) · Habiba Ziad (221006514) · Marwan Ehab (221004419) · Ali Hazem ([ID])

A cube bounces along a 3D path of tiles, landing on one tile per beat of the music. The player presses the key for the tile's lane at the moment the cube lands. Every press is judged **Perfect / Good / Miss**, scored with a combo multiplier, and logged so we can measure **timing error, hit accuracy and frame rate**.

---

## 1. Requirements

| Item | Version |
|---|---|
| Unity | **6000.7.1f1** (Unity 6.7 LTS), Universal 3D (URP) template |
| Input | Unity **Input System** package (already in the project), keyboard |
| OS | Windows 10/11 (tested), macOS should also work |
| Analysis (optional) | Python 3.9+ with `numpy` and `matplotlib` |

No VR headset, webcam or extra hardware is needed. Headphones are recommended.

## 2. Setup and running

1. Open the `MusicCube` folder in **Unity Hub → Add → Add project from disk**, using Unity **6000.7.1f1**.
2. Wait for the import to finish.
3. Menu **MusicCube → 1. Analyze Songs + Generate Beatmaps**. This measures the BPM and first beat of every song in `Assets/Resources/Songs` and writes 4 beatmaps per song to `Assets/Resources/Beatmaps`.
4. Menu **MusicCube → 2. Create Game Scene** (creates `Assets/Scenes/Game.unity`).
5. Press **Play**.

### Controls
| Key | Action |
|---|---|
| ← / A / F | Left lane |
| → / D / J | Right lane |
| Space | Tap during calibration |
| Esc | Back to menu |

### Menu
- **Song**, **Difficulty** (Easy = a tile every 2 beats, Hard = every beat), **Beatmap** (Grid = from BPM, Auto = from beat detection), **Player** name (used in the logs).
- **CALIBRATE** – press Space on 24 clicks; the median error is saved as this computer's latency offset. *Do this once per computer and headphones before testing.*
- **SYNC TEST** – plays the selected song and compares the audio clock with the frame clock, optionally with lag spikes.

### Building a standalone version (optional)
File → Build Profiles → Windows → Build. `Game.unity` is already the first scene. The game writes its `Results` folder next to the `.exe`.

## 3. Adding a new song
1. Put a `.wav` or `.mp3` with a **steady tempo** (electronic/pop, not classical) in `Assets/Resources/Songs`.
2. Run **MusicCube → 1. Analyze Songs + Generate Beatmaps**.
3. Optional: in `Assets/Resources/Songs/song_settings.json` set a display name, a credit, or your own `bpm` / `firstBeatOffset` (leave `bpm: 0` and `firstBeatOffset: -1` to use the automatic estimate), then run step 2 again.

## 4. Architecture

```
            OFFLINE (Editor tool)                                RUN TIME (Game scene)
 Song audio ─► OnsetDetector ─► EstimateBeatGrid ─► BeatmapBuilder ─► JSON beatmaps
               (STFT, spectral flux,  (comb search over                    │
                adaptive peaks)        tempo + phase)                      ▼
                                                       SongLibrary ─► GameManager (menu / play / results)
                                                                        │
       AudioSettings.dspTime ─► Conductor (smoothed audio clock) ──────┤
                                                                        ├─► TrackBuilder  (tiles, glow, rails)
       Keyboard events (timestamped) ─► HitJudge (judgement, score) ───┤─► PlayerCube    (bounce on beat)
                                                                        ├─► Effects       (sparks)
                                                                        └─► SessionLogger (CSV results)
       CalibrationMode (latency) · SyncTest (clock drift experiment)
```

| Script | Folder | Purpose |
|---|---|---|
| `Conductor.cs` | Scripts | Audio-clock timer: `PlayScheduled`, dspTime smoothing, latency offset, event-time → song-time |
| `OnsetDetector.cs` | Scripts | FFT, log spectral flux, adaptive peak picking, comb tempo/phase estimate, autocorrelation estimate |
| `BeatmapBuilder.cs` | Scripts | Grid and Auto beatmaps, lane assignment |
| `Beatmap.cs`, `SongSettings.cs` | Scripts | Data formats (JSON) |
| `AutoBeatmapGenerator.cs`, `BeatmapGenerator.cs` | Scripts | Per-song generator components (also usable by hand) |
| `BeatmapLoader.cs`, `BeatPulse.cs`, `NoteFlash.cs` | Scripts | Test helpers used in `SampleScene` during development |
| `Editor/MusicCubeTools.cs` | Scripts/Editor | Menu tools, import settings for songs |
| `Game/*.cs` | Scripts/Game | Bootstrap, game flow and UI, tiles, cube, input and judgement, effects |
| `Measurement/*.cs` | Scripts/Measurement | CSV logging, calibration, sync drift test |
| `Tools/analyze_results.py` | Tools | Tables and figures from the CSV files |

### Key algorithms
- **Audio clock:** song position = smoothed dspTime − scheduled start − first-beat offset − latency. Smoothing extrapolates between audio-buffer updates with the real-time clock and never goes backwards.
- **Input timing:** each key press uses its Input System event timestamp (`CallbackContext.time`), converted to song time. Windows: Perfect ±50 ms, Good ±100 ms, ignored beyond ±150 ms.
- **Onset detection:** 1024-sample Hann frames, hop 512, log-compressed spectral flux (γ = 100), z-score, onset = local max (±30 ms) above local mean (−100…+30 ms) + 0.35, min gap 100 ms.
- **Tempo + first beat:** comb search over 70–180 BPM and all phases, with a log-Gaussian prior around 120 BPM.
- **Auto beatmaps:** strongest onsets at least 0.9 s (Easy) / 0.4 s (Hard) apart, snapped to half beats.

## 5. Reproducing the evaluation

All results are written to `MusicCube/Results/`:

| File | Content |
|---|---|
| `hits.csv` | One row per tile: player, song, difficulty, beatmap type, timing error (event and frame-based), judgment |
| `sessions.csv` | One row per play: score, accuracy, mean/SD error, average and 1%-low FPS, CPU, GPU |
| `frames/frames_<session>.csv` | Every frame time of a play |
| `calibration.csv` | Every calibration tap, before (`measure`) and after (`verify`) |
| `sync_test_<date>.csv` | Clock drift test |
| `song_analysis.csv`, `onsets_<song>.csv` | Tempo estimates and frame-by-frame onset detection |

**Test procedure:** see `TESTING.md`. Then run:

```
pip install numpy matplotlib
python Tools/analyze_results.py
```

This creates `Results/figures/*.png`, `Results/summary.md` and `Results/paper_tables.tex`.

## 6. Individual contributions

| Member | Technical contribution |
|---|---|
| Aya Ashraf (221005818) | Audio and timing: Conductor (audio clock), input timestamps, latency calibration, sync drift test |
| Ali Hazem ([ID]) | Beat detection: onset detection, tempo/phase estimation, beatmap generation, song analysis tool |
| Habiba Ziad (221006514) | Gameplay and visuals: tile track, bouncing cube, input timestamps, judgement and scoring, glow, sparks, camera, menus, HUD, results screen |
| Marwan Ehab (221004419) | Evaluation and delivery: session logging, user tests, analysis script, paper, presentation, demo video, package |

## 7. Credits and AI disclosure

- Music by **Kevin MacLeod (incompetech.com)**, licensed under Creative Commons: By Attribution 4.0: "Intuit", "Carefree", "Airport Lounge". Songs were shortened to 150 s with a fade-out.
- Click track generated with Audacity.
- All 3D objects are Unity primitives; no third-party assets or code libraries besides Unity packages (URP, Input System).
- Methods follow Bello et al. (2005), Dixon (2006) and Scheirer (1998); see the paper.
- **AI use:** [Describe honestly, e.g. "An AI assistant (Claude) was used to help write and explain code, plan the project and draft documents. The team reviewed, tested and can explain all code, and all reported results were measured by the team."]
