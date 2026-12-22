using UnityEngine;

// Helpers to make simple glowing 3D objects from Unity primitives (no imported models needed).
public static class Visuals
{
    public static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 scale, Color color, float glow = 0f)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        SetColor(go.GetComponent<Renderer>(), color, glow);
        return go;
    }

    /// Sets base colour and (if glow > 0) emission, so the object shines with bloom.
    public static void SetColor(Renderer r, Color color, float glow = 0f)
    {
        if (r == null) return;
        var m = r.material;
        m.color = color;
        if (m.HasProperty("_EmissionColor"))
        {
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * glow);
            }
            else m.SetColor("_EmissionColor", Color.black);
        }
    }
}
