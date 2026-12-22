using System.Collections.Generic;
using UnityEngine;

// TrackBuilder: builds the 3D path of tiles from a beatmap and animates them.
// Each note becomes a tile at  z = beat * unitsPerBeat,  x = lane position.
// Tiles light up as they approach, flash when hit, and drop and turn red when missed.
public class TrackBuilder : MonoBehaviour
{
    public float unitsPerBeat = 2.2f;
    public float laneSpacing = 2.4f;
    public static readonly Vector3 TileScale = new Vector3(1.8f, 0.3f, 1.8f);

    public enum TileState { Waiting, Hit, Missed }

    public class Tile
    {
        public int index;
        public NoteData note;
        public double time;          // seconds since beat 0
        public Vector3 position;
        public GameObject go;
        public Renderer rend;
        public Color color;
        public TileState state;
        public float stateTime;      // Time.time when the state changed
        public bool perfect;
    }

    public readonly List<Tile> tiles = new List<Tile>();
    public int LaneCount { get; private set; } = 2;
    Transform root;
    readonly List<Renderer> rails = new List<Renderer>();
    readonly List<Transform> pillars = new List<Transform>();
    static readonly Color[] laneColors = { UIKit.Cyan, UIKit.Magenta, new Color(0.3f, 1f, 0.5f), UIKit.Gold };

    public float LaneX(int lane) => (lane - (LaneCount - 1) * 0.5f) * laneSpacing;
    public static Color LaneColor(int lane) => laneColors[Mathf.Abs(lane) % laneColors.Length];

    public void Build(Beatmap map, float secondsPerBeat)
    {
        Clear();
        LaneCount = Mathf.Max(1, map.laneCount);
        root = new GameObject("Track").transform;

        float lastZ = 0f;
        for (int i = 0; i < map.notes.Count; i++)
        {
            var n = map.notes[i];
            var pos = new Vector3(LaneX(n.lane), 0f, n.beat * unitsPerBeat);
            var col = LaneColor(n.lane);
            var go = Visuals.Cube("Tile " + i, root, pos, TileScale, col * 0.35f);
            tiles.Add(new Tile
            {
                index = i, note = n, time = n.beat * secondsPerBeat, position = pos,
                go = go, rend = go.GetComponent<Renderer>(), color = col, state = TileState.Waiting
            });
            lastZ = pos.z;
        }

        // Side rails and pillars give a sense of speed and pulse on the beat
        float railX = LaneX(LaneCount - 1) + laneSpacing * 0.5f + 0.9f;
        float length = lastZ + 40f;
        for (int side = -1; side <= 1; side += 2)
        {
            var rail = Visuals.Cube("Rail", root, new Vector3(side * railX, -0.4f, length * 0.5f - 10f), new Vector3(0.12f, 0.12f, length), UIKit.Magenta * 0.6f, 1.5f);
            rails.Add(rail.GetComponent<Renderer>());
            for (float z = -8f; z < length; z += unitsPerBeat * 4f)
            {
                var p = Visuals.Cube("Pillar", root, new Vector3(side * (railX + 1.5f), 0.5f, z), new Vector3(0.35f, 3f, 0.35f), new Color(0.25f, 0.2f, 0.6f), 0.6f);
                pillars.Add(p.transform);
            }
        }
    }

    public void Clear()
    {
        if (root != null) Destroy(root.gameObject);
        tiles.Clear(); rails.Clear(); pillars.Clear();
        root = null;
    }

    public void SetState(Tile t, TileState state, bool perfect)
    {
        t.state = state;
        t.perfect = perfect;
        t.stateTime = Time.time;
    }

    /// Animate tiles. songBeats = current song position in beats.
    public void Animate(double songBeats)
    {
        if (root == null) return;
        float phase = (float)(songBeats - System.Math.Floor(songBeats));
        float beatPulse = songBeats >= 0 ? Mathf.Pow(1f - phase, 3f) : 0f;

        foreach (var t in tiles)
        {
            float beatsAway = (float)(t.note.beat - songBeats);
            if (beatsAway > 30f || beatsAway < -8f)
            {
                if (t.go.activeSelf) t.go.SetActive(false);
                continue;
            }
            if (!t.go.activeSelf) t.go.SetActive(true);
            var tr = t.go.transform;

            switch (t.state)
            {
                case TileState.Waiting:
                {
                    float approach = Mathf.Clamp01(1f - beatsAway / 8f);          // 0 far away, 1 when due
                    float glow = 0.4f + 1.6f * approach * approach + 0.6f * beatPulse * approach;
                    Visuals.SetColor(t.rend, Color.Lerp(t.color * 0.3f, t.color, approach), glow);
                    tr.localPosition = t.position;
                    tr.localScale = TileScale;
                    break;
                }
                case TileState.Hit:
                {
                    float a = Mathf.Clamp01((Time.time - t.stateTime) / 0.35f);
                    Color flash = t.perfect ? Color.white : Color.Lerp(Color.white, t.color, 0.5f);
                    Visuals.SetColor(t.rend, Color.Lerp(flash, t.color * 0.5f, a), Mathf.Lerp(4f, 0.6f, a));
                    float pop = 1f + 0.35f * (1f - a) * (1f - a);
                    tr.localScale = new Vector3(TileScale.x * pop, TileScale.y, TileScale.z * pop);
                    tr.localPosition = t.position + Vector3.down * 0.1f * (1f - a);
                    break;
                }
                case TileState.Missed:
                {
                    float a = Mathf.Clamp01((Time.time - t.stateTime) / 0.6f);
                    Visuals.SetColor(t.rend, Color.Lerp(UIKit.Red, new Color(0.2f, 0.05f, 0.05f), a), 1.2f * (1f - a));
                    tr.localPosition = t.position + Vector3.down * (2.5f * a * a);
                    break;
                }
            }
        }

        foreach (var r in rails) Visuals.SetColor(r, UIKit.Magenta * 0.6f, 1f + 3f * beatPulse);
        foreach (var p in pillars) p.localScale = new Vector3(0.35f, 3f + 1.2f * beatPulse, 0.35f);
    }
}
