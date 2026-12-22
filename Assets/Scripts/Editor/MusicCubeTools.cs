using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor menu "MusicCube": one-click tools for the whole project.
public static class MusicCubeTools
{
    const string SongsFolder = "Assets/Resources/Songs";
    const string SettingsPath = "Assets/Resources/Songs/song_settings.json";
    const string GameScenePath = "Assets/Scenes/Game.unity";

    [MenuItem("MusicCube/1. Analyze Songs + Generate Beatmaps", priority = 1)]
    public static void AnalyzeAll()
    {
        Directory.CreateDirectory(SongsFolder);
        AssetDatabase.Refresh();

        var settings = File.Exists(SettingsPath)
            ? JsonUtility.FromJson<SongSettingsList>(File.ReadAllText(SettingsPath)) ?? new SongSettingsList()
            : new SongSettingsList();

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SongsFolder });
        if (guids.Length == 0)
        {
            EditorUtility.DisplayDialog("MusicCube", "No songs found.\n\nPut your audio files (.wav or .mp3) in\nAssets/Resources/Songs\nand run this again.", "OK");
            return;
        }

        var summary = new StringBuilder();
        var csv = new StringBuilder("song,length_s,estimated_bpm,autocorr_bpm,estimated_offset_s,confidence,used_bpm,used_offset_s,onsets,analysis_ms,grid_easy,grid_hard,auto_easy,auto_hard\n");
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;
            EditorUtility.DisplayProgressBar("MusicCube", "Analyzing " + clip.name, (float)i / guids.Length);

            var data = SongAnalysis.Analyze(clip);
            if (data == null) continue;

            var s = settings.Find(clip.name);
            if (s == null)
            {
                s = new SongSetting { audioFile = clip.name, displayName = clip.name.Replace('_', ' '), credit = "" };
                settings.songs.Add(s);
            }
            s.estimatedBpm = data.grid.bpm;
            s.estimatedOffset = (float)data.grid.firstBeatTime;
            s.confidence = data.grid.confidence;

            float bpm = s.UsedBpm, offset = s.UsedOffset;
            var o = new BeatmapBuilder.Options();
            var maps = new[]
            {
                BeatmapBuilder.BuildGrid(clip.name, clip.name, bpm, offset, clip.length, false, o),
                BeatmapBuilder.BuildGrid(clip.name, clip.name, bpm, offset, clip.length, true, o),
                BeatmapBuilder.BuildFromOnsets(clip.name, clip.name, bpm, offset, clip.length, false, data.result.onsets, o: o),
                BeatmapBuilder.BuildFromOnsets(clip.name, clip.name, bpm, offset, clip.length, true, data.result.onsets, o: o)
            };
            foreach (var m in maps)
            {
                m.displayName = s.displayName;
                m.credit = s.credit;
                BeatmapFiles.Save(m, $"{clip.name}_{m.difficulty}_{m.mapType}.json");
            }
            SongAnalysis.SaveCsv(data, clip.name);

            summary.AppendLine($"{clip.name}: estimated {data.grid.bpm:F2} BPM, first beat {data.grid.firstBeatTime:F3} s, confidence {data.grid.confidence:F1}" +
                               (s.bpm > 0 || s.firstBeatOffset >= 0 ? $"  (using your values: {bpm} BPM, {offset} s)" : ""));
            csv.AppendLine(string.Format(inv, "{0},{1:F2},{2:F2},{13:F2},{3:F3},{4:F2},{5:F2},{6:F3},{7},{8},{9},{10},{11},{12}",
                clip.name, clip.length, data.grid.bpm, data.grid.firstBeatTime, data.grid.confidence, bpm, offset,
                data.result.onsets.Count, data.milliseconds, maps[0].notes.Count, maps[1].notes.Count, maps[2].notes.Count, maps[3].notes.Count, data.result.estimatedBpm));
        }
        EditorUtility.ClearProgressBar();

        File.WriteAllText(SettingsPath, JsonUtility.ToJson(settings, true));
        File.WriteAllText(Path.Combine(BeatmapFiles.ResultsFolder, "song_analysis.csv"), csv.ToString());
        AssetDatabase.Refresh();

        Debug.Log("MusicCube analysis done:\n" + summary);
        EditorUtility.DisplayDialog("MusicCube",
            "Done! 4 beatmaps per song were saved in Assets/Resources/Beatmaps.\n\n" + summary +
            "\nConfidence above 3 = clear steady beat.\nTo override a BPM or offset, edit Assets/Resources/Songs/song_settings.json and run this again.", "OK");
    }

    [MenuItem("MusicCube/2. Create Game Scene", priority = 2)]
    public static void CreateGameScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cam = new GameObject("Main Camera");
        cam.tag = "MainCamera";
        cam.AddComponent<Camera>();
        cam.AddComponent<AudioListener>();

        var light = new GameObject("Directional Light");
        var l = light.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 1.1f;
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        new GameObject("MusicCube Game").AddComponent<GameBootstrap>();

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, GameScenePath);

        // Put the game scene first in the build
        var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(GameScenePath, true) };
        foreach (var s in EditorBuildSettings.scenes) if (s.path != GameScenePath) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();

        EditorUtility.DisplayDialog("MusicCube", "Game scene created: " + GameScenePath + "\n\nPress Play to start the game.", "OK");
    }

    [MenuItem("MusicCube/Open Results Folder", priority = 20)]
    public static void OpenResults() => EditorUtility.RevealInFinder(BeatmapFiles.ResultsFolder);

    [MenuItem("MusicCube/Reset Calibration", priority = 21)]
    public static void ResetCalibration()
    {
        PlayerPrefs.DeleteKey(GameSettings.LatencyKey);
        Debug.Log("Calibration reset to 0 ms.");
    }
}

// Every song in Assets/Resources/Songs is imported uncompressed and fully loaded,
// so playback starts exactly on time and the samples can be read for analysis.
public class SongImportSettings : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Songs/")) return;
        var importer = (AudioImporter)assetImporter;
        var s = importer.defaultSampleSettings;
        s.loadType = AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.PCM;
        importer.defaultSampleSettings = s;
        importer.loadInBackground = false;
    }
}
