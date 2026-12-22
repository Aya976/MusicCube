using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// GameBootstrap: put this on one empty GameObject in a scene (MusicCube → Create Game Scene does it).
// It creates everything the game needs at runtime: camera settings, lights, glow, the Conductor and the GameManager.
public class GameBootstrap : MonoBehaviour
{
    public static readonly Color Background = new Color(0.03f, 0.02f, 0.08f);

    void Awake()
    {
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 1;

        // Camera
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Background;
        cam.fieldOfView = 62f;
        cam.farClipPlane = 200f;

        // Fog for depth
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Background;
        RenderSettings.fogStartDistance = 18f;
        RenderSettings.fogEndDistance = 70f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.25f, 0.22f, 0.4f);

        if (FindAnyObjectByType<Light>() == null)
        {
            var l = new GameObject("Directional Light").AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1f;
            l.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        AddBloom(cam);

        // Conductor (audio clock)
        var condGo = new GameObject("Conductor");
        condGo.AddComponent<AudioSource>();
        var conductor = condGo.AddComponent<Conductor>();
        conductor.autoPlayOnStart = false;
        conductor.logBeats = false;

        gameObject.AddComponent<GameManager>();
    }

    // Glow effect (URP Bloom) so emissive tiles shine
    static void AddBloom(Camera cam)
    {
        try
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
            var vgo = new GameObject("Glow Volume");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(1.2f);
            bloom.threshold.Override(0.9f);
            bloom.scatter.Override(0.65f);
            vol.profile = profile;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Bloom not available: " + e.Message);
        }
    }
}
