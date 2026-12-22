# MusicCube – Test procedure (for the evaluation in the paper)

Do all tests on the computer you will demo on. Use the **same headphones** for every test. Close other programs.

## 0. Before testing (once per computer)
1. Unity: MusicCube → 1. Analyze Songs + Generate Beatmaps. Keep the window text (or `Results/song_analysis.csv`).
2. MusicCube → 2. Create Game Scene → Play.
3. **Calibrate:** CALIBRATE → tap Space on every click → **SAVE + CHECK** → tap again → **KEEP + MENU**.
   This gives the "before / after calibration" result.

## 1. Player tests (hit accuracy + timing error)
- Players: **at least 5** (the 3 team members plus at least 2 friends or classmates).
- Each player types their name in **PLAYER** (e.g. P1, P2… – no real names needed).
- Each player plays, in this order:

| # | Song | Difficulty | Beatmap |
|---|---|---|---|
| 1 | Intuit (slow) | Easy | Grid |
| 2 | Intuit (slow) | Hard | Grid |
| 3 | Carefree (medium) | Easy | Grid |
| 4 | Carefree (medium) | Hard | Grid |
| 5 | Airport Lounge (fast) | Easy | Grid |
| 6 | Airport Lounge (fast) | Hard | Grid |
| 7 | Carefree (medium) | Easy | **Auto** |
| 8 | Carefree (medium) | Hard | **Auto** |

- One practice run on any song first (not counted: press Esc to quit it – runs you quit are marked as not completed and are ignored by the analysis).
- Each song is 2.5 minutes, so one player needs about 25 minutes.

## 2. Frame rate on 2 computers
Play one song (e.g. Carefree Hard Grid) on a **second laptop** too. The FPS is saved automatically in `sessions.csv`. Then copy that laptop's `Results/hits.csv`, `sessions.csv` and `frames/` into the main `Results` folder (append the rows of the CSV files, keep one header).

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
