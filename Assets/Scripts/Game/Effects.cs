using System.Collections.Generic;
using UnityEngine;

// Effects: small cube "sparks" that burst out of a tile when it is hit (pooled, no allocations while playing).
public class Effects : MonoBehaviour
{
    class Spark { public Transform t; public Renderer r; public Vector3 v; public float life, maxLife; public bool active; }
    readonly List<Spark> pool = new List<Spark>();
    Transform root;

    void Awake()
    {
        root = new GameObject("Sparks").transform;
        for (int i = 0; i < 120; i++)
        {
            var go = Visuals.Cube("Spark", root, Vector3.zero, Vector3.one * 0.15f, Color.white, 3f);
            go.SetActive(false);
            pool.Add(new Spark { t = go.transform, r = go.GetComponent<Renderer>() });
        }
    }

    public void Burst(Vector3 at, Color color, int count)
    {
        foreach (var s in pool)
        {
            if (count <= 0) break;
            if (s.active) continue;
            count--;
            s.active = true;
            s.t.gameObject.SetActive(true);
            s.t.position = at + Random.insideUnitSphere * 0.3f;
            s.v = new Vector3(Random.Range(-3f, 3f), Random.Range(3f, 7f), Random.Range(-2f, 3f));
            s.maxLife = s.life = Random.Range(0.35f, 0.6f);
            Visuals.SetColor(s.r, color, 3f);
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (var s in pool)
        {
            if (!s.active) continue;
            s.life -= dt;
            if (s.life <= 0f) { s.active = false; s.t.gameObject.SetActive(false); continue; }
            s.v += Vector3.down * 14f * dt;
            s.t.position += s.v * dt;
            s.t.Rotate(400f * dt, 300f * dt, 0f);
            s.t.localScale = Vector3.one * (0.18f * (s.life / s.maxLife));
        }
    }
}
