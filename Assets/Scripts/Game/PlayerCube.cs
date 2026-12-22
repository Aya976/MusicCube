using System.Collections.Generic;
using UnityEngine;

// PlayerCube: the cube that bounces from tile to tile.
// Its position is calculated from the SONG POSITION (not from frame time),
// so it always lands on a tile exactly when that tile's beat is heard.
public class PlayerCube : MonoBehaviour
{
    public float size = 0.8f;
    TrackBuilder track;
    Transform cube;
    Light glow;
    readonly List<float> beats = new List<float>();
    readonly List<Vector3> points = new List<Vector3>();
    float TopY => TrackBuilder.TileScale.y * 0.5f + size * 0.5f;

    public Vector3 Position => cube != null ? cube.position : Vector3.zero;

    void EnsureCube()
    {
        if (cube != null) return;
        var go = Visuals.Cube("Player Cube", null, Vector3.zero, Vector3.one * size, Color.white, 1.2f);
        cube = go.transform;
        var lightGo = new GameObject("Cube Light");
        lightGo.transform.SetParent(cube, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 8f;
        glow.intensity = 3f;
        glow.color = new Color(0.8f, 0.85f, 1f);
    }

    /// Prepare the bounce path from the track's tiles.
    public void SetPath(TrackBuilder t)
    {
        EnsureCube();
        track = t;
        beats.Clear(); points.Clear();
        if (t.tiles.Count == 0) return;

        // A starting point two beats before the first tile
        float firstBeat = t.tiles[0].note.beat;
        beats.Add(Mathf.Max(0f, firstBeat - 2f));
        points.Add(new Vector3(0f, TopY, (firstBeat - 2f) * t.unitsPerBeat));
        foreach (var tile in t.tiles)
        {
            beats.Add(tile.note.beat);
            points.Add(tile.position + Vector3.up * TopY);
        }
    }

    /// Idle display for the menu: slowly spinning cube.
    public void Idle(Vector3 at)
    {
        EnsureCube();
        cube.position = at + Vector3.up * (0.3f * Mathf.Sin(Time.time * 2f));
        cube.rotation = Quaternion.Euler(20f, Time.time * 40f, 10f);
        cube.localScale = Vector3.one * size;
    }

    public void Hide() { if (cube != null) cube.gameObject.SetActive(false); }
    public void Show() { EnsureCube(); cube.gameObject.SetActive(true); }

    /// Place the cube for the current song position (in beats).
    public void Animate(double songBeats)
    {
        if (cube == null || points.Count == 0) return;
        float b = (float)songBeats;

        if (b <= beats[0])
        {
            // Waiting at the start, small bob on the beat
            float ph = b - Mathf.Floor(b);
            cube.position = points[0] + Vector3.up * (0.15f * Mathf.Abs(Mathf.Sin(ph * Mathf.PI)));
            cube.rotation = Quaternion.identity;
            cube.localScale = Vector3.one * size;
            return;
        }

        int last = beats.Count - 1;
        if (b >= beats[last])
        {
            // After the last tile: glide forward
            cube.position = points[last] + Vector3.forward * ((b - beats[last]) * (track != null ? track.unitsPerBeat : 2f));
            cube.rotation = Quaternion.identity;
            Squash(b - beats[last]);
            return;
        }

        // Find the hop we are in: from point i to point i+1
        int i = beats.BinarySearch(b);
        if (i < 0) i = ~i - 1;
        i = Mathf.Clamp(i, 0, last - 1);
        float gap = Mathf.Max(0.01f, beats[i + 1] - beats[i]);
        float u = Mathf.Clamp01((b - beats[i]) / gap);

        Vector3 p = Vector3.Lerp(points[i], points[i + 1], u);
        float height = Mathf.Clamp(0.6f + 0.45f * gap, 0.8f, 2.4f);
        p.y += height * 4f * u * (1f - u);                       // parabola: 0 at both tiles
        cube.position = p;
        cube.rotation = Quaternion.Euler(90f * u, 0f, 0f);       // one quarter-flip per hop, lands flat
        Squash((b - beats[i]) * 1f);
    }

    void Squash(float beatsSinceLanding)
    {
        float k = Mathf.Exp(-beatsSinceLanding * 10f);
        cube.localScale = new Vector3(size * (1f + 0.25f * k), size * (1f - 0.3f * k), size * (1f + 0.25f * k));
    }
}
