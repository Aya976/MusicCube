using UnityEngine;

// BeatPulse: makes this object "pop" and flash on every beat.
// Used to check the sync by eye: the flash should happen exactly when you hear the click.
// It reads the song position from the Conductor every frame, so it never drifts.
public class BeatPulse : MonoBehaviour
{
    [Tooltip("How much bigger the object gets on the beat (0.4 = 40% bigger).")]
    public float pulseSize = 0.4f;

    [Tooltip("How long the pulse lasts, as a fraction of one beat.")]
    [Range(0.05f, 1f)]
    public float pulseLength = 0.25f;

    public Color normalColor = new Color(0.35f, 0.30f, 0.90f);   // purple
    public Color flashColor = Color.white;

    Vector3 baseScale;
    Renderer rend;

    void Start()
    {
        baseScale = transform.localScale;
        rend = GetComponent<Renderer>();
        if (rend != null) rend.material.color = normalColor;
    }

    void Update()
    {
        Conductor c = Conductor.Instance;
        if (c == null || c.SongPosition < 0) return;   // song hasn't started yet

        // Phase = how far we are through the current beat: 0.0 exactly on the beat, 0.99 just before the next one
        double beats = c.SongPositionInBeats;
        float phase = (float)(beats - System.Math.Floor(beats));

        // k = 1 exactly on the beat, then fades to 0 by the end of the pulse
        float t = Mathf.Clamp01(phase / pulseLength);
        float k = (1f - t) * (1f - t);

        transform.localScale = baseScale * (1f + pulseSize * k);
        if (rend != null) rend.material.color = Color.Lerp(normalColor, flashColor, k);
    }
}
