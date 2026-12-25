# MusicCube – Test procedure (for the evaluation in the paper)

> **Protocol actually used for the submitted results (25 Dec 2026):** 3 players (P1–P3) × 3 runs: Intuit, Carefree and Airport Lounge, each on **Easy / Grid**, played to the end, latency offset 0 ms, one laptop. The full 7-run protocol below is the recommended version for future tests.

Do all tests on the computer you will demo on. Use the **same sound output** (laptop speakers) for every test, at the same volume. Close other programs.

## 0. Before testing (once per computer)
1. Unity: MusicCube → 1. Analyze Songs + Generate Beatmaps. Keep the window text (or `Results/song_analysis.csv`).
2. MusicCube → 2. Create Game Scene → Play.
3. **Calibrate:** CALIBRATE → tap Space on every click → **SAVE + CHECK** → tap again → **KEEP + MENU**.
   This gives the "before / after calibration" result.

## 1. Player tests on two laptops at the same time (about 1 hour)
- **Players:** the 3 team members (codes P1–P3), as agreed with Prof. Fahmy. With two laptops, two people can test at the same time.
- **One laptop:** P1, P2, P3 one after another (about 35 min).  **Two laptops:** laptop 1 P1 then P2, laptop 2 P3.
- Calibrate **each laptop once** before its first player (see step 0), with the same sound output used for the tests.
- Each player types their code in **PLAYER**, does one practice run and quits it with **Esc** (quit runs are not counted), then plays these 7 runs **to the end**:

| # | Song | Difficulty | Beatmap |
|---|---|---|---|
| 1 | Intuit (slow) | Easy | Grid |
| 2 | Intuit (slow) | Hard | Grid |
| 3 | Carefree (medium) | Easy | Grid |
| 4 | Carefree (medium) | Hard | Grid |
| 5 | Airport Lounge (fast) | Easy | Grid |
| 6 | Airport Lounge (fast) | Hard | Grid |
| 7 | Carefree (medium) | Hard | **Auto** |

## 2. Collect laptop 2's results
- Laptop 2 writes its own `Results` folder: next to `MusicCube.exe` (build), or inside its MusicCube project folder (Unity).
- Copy that whole folder into **your** `MusicCube/Results/` and rename it **`laptop2`**, so you get `MusicCube/Results/laptop2/hits.csv`, `.../sessions.csv`, `.../frames/`.
- The analysis script merges it automatically, and the two laptops give the frame-rate comparison.

### Making the .exe for laptop 2 (no Unity needed there)
1. In Unity: **File → Build Profiles** → select **Windows** → check that **Scenes/Game** is ticked in the scene list → **Build**.
2. Choose a new empty folder **outside** the project, e.g. `D:\semester 9\multimedia and VR\projects\final\Build` (5–10 min).
3. Zip the whole Build folder → copy to laptop 2 (USB/Drive) → unzip → run **MusicCube.exe**.

## 3. Sync drift test
1. Menu: select **Carefree**, make sure **SYNC TEST LAG SPIKES: ON**.
2. SYNC TEST → let it run to the end (150 s). Watch the right (frame-clock) cube fall behind after each freeze.
3. Optional: run it once more with lag spikes OFF (shows that both clocks agree when nothing goes wrong).

## 4. Beat detection
Nothing to do – step 0 already saved `song_analysis.csv` and `onsets_<song>.csv`.
For a visual check, play a song on **Auto** and watch whether tiles land on drum hits.

## 5. Make the tables and figures
```
pip install numpy matplotlib
python Tools/analyze_results.py
```
Open `Results/summary.md` and copy the numbers into the red **[ ]** places in the paper. Copy `Results/figures/*.png` into `Paper/figures/` (rename the sync figure to `sync_test.png`).

## 6. Screenshots and video
- **Screenshot** while playing (Windows: Win + Shift + S) → save as `Paper/figures/gameplay.png`.
- **Demo.mp4 (1–3 min):** record with Xbox Game Bar (Win + G) or OBS: menu → calibration (15 s) → one song on Hard (60 s) → results screen → sync test with lag spikes (20 s).
