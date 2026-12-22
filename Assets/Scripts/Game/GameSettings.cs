using UnityEngine;

// Settings saved on this computer between runs (PlayerPrefs).
public static class GameSettings
{
    public const string LatencyKey = "MusicCube.LatencyOffset";
    const string PlayerKey = "MusicCube.Player";

    /// Audio/input latency in seconds, measured by the calibration screen.
    public static float LatencyOffset
    {
        get => PlayerPrefs.GetFloat(LatencyKey, 0f);
        set { PlayerPrefs.SetFloat(LatencyKey, value); PlayerPrefs.Save(); }
    }

    public static string PlayerName
    {
        get => PlayerPrefs.GetString(PlayerKey, "Player1");
        set { PlayerPrefs.SetString(PlayerKey, value); PlayerPrefs.Save(); }
    }

    static string HsKey(Beatmap m) => $"MusicCube.HS.{m.audioFile}.{m.difficulty}.{m.mapType}";
    public static int GetHighScore(Beatmap m) => m == null ? 0 : PlayerPrefs.GetInt(HsKey(m), 0);
    public static bool TrySetHighScore(Beatmap m, int score)
    {
        if (m == null || score <= GetHighScore(m)) return false;
        PlayerPrefs.SetInt(HsKey(m), score);
        PlayerPrefs.Save();
        return true;
    }
}
