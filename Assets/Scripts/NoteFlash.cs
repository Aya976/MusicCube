using UnityEngine;

// NoteFlash: a test helper. The cube flashes ONLY when a note from the beatmap is due,
// in the colour of the note's lane (blue = left, red = right).
// Lets you check the beatmap with your eyes and ears before the real tiles exist.
public class NoteFlash : MonoBehaviour
{
    public Color[] laneColors =
    {
        new Color(0.20f, 0.60f, 1.00f),  // lane 0: blue (left)
        new Color(1.00f, 0.30f, 0.40f),  // lane 1: red (right)
        new Color(0.30f, 1.00f, 0.50f),  // lane 2: green
        new Color(1.00f, 0.90f, 0.30f)   // lane 3: yellow
    };
    public Color idleColor = new Color(0.15f, 0.15f, 0.20f);
    public float pulseSize = 0.4f;
    [Tooltip("How long a flash lasts, in beats.")]
    public float flashBeats = 0.5f;

    Vector3 baseScale;
    Renderer rend;
    int nextNote = 0;
    double lastNoteBeat = double.NegativeInfinity;
    int lastLane = 0;

    void Start()
    {
        baseScale = transform.localScale;
        rend = GetComponent<Renderer>();
        if (rend != null) rend.material.color = idleColor;
    }

    void Update()
    {
        Conductor c = Conductor.Instance;
        BeatmapLoader loader = BeatmapLoader.Instance;
        if (c == null || loader == null || loader.Map == null) return;

        var notes = loader.Map.notes;
        double pos = c.SongPositionInBeats;

        // Move past every note whose beat has been reached
        while (nextNote < notes.Count && pos >= notes[nextNote].beat)
        {
            lastNoteBeat = notes[nextNote].beat;
            lastLane = notes[nextNote].lane;
            nextNote++;
        }

        float since = (float)(pos - lastNoteBeat);
        float k = Mathf.Clamp01(1f - since / flashBeats);
        k *= k;

        transform.localScale = baseScale * (1f + pulseSize * k);
        if (rend != null)
            rend.material.color = Color.Lerp(idleColor, laneColors[lastLane % laneColors.Length], k);
    }
}
