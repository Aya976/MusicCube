using UnityEngine;

// UIKit: shared look for all on-screen menus (Unity IMGUI, drawn in OnGUI).
// Everything is scaled to the screen height so it looks the same at any resolution.
public static class UIKit
{
    public static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);
    public static readonly Color Magenta = new Color(1f, 0.35f, 0.85f);
    public static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
    public static readonly Color Red = new Color(1f, 0.35f, 0.35f);
    public static readonly Color PanelColor = new Color(0.06f, 0.05f, 0.12f, 0.85f);

    public static GUIStyle Title, H2, Body, Small, Big, Button, ButtonOn, Field, Center;
    static Texture2D white, panelTex, btnTex, btnHover, btnOnTex;
    static float builtScale = -1;

    public static float S => Mathf.Min(Screen.height / 1080f, Screen.width / 1920f);

    static Texture2D Tex(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    public static void Init()
    {
        if (white == null)
        {
            white = Tex(Color.white);
            panelTex = Tex(PanelColor);
            btnTex = Tex(new Color(0.18f, 0.15f, 0.32f, 0.95f));
            btnHover = Tex(new Color(0.28f, 0.22f, 0.5f, 1f));
            btnOnTex = Tex(new Color(0.55f, 0.3f, 0.95f, 1f));
        }
        if (Mathf.Approximately(builtScale, S) && Title != null) return;
        builtScale = S;

        Title = Label(78, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        H2 = Label(34, FontStyle.Bold, Cyan, TextAnchor.MiddleLeft);
        Body = Label(26, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
        Small = Label(20, FontStyle.Normal, new Color(0.8f, 0.8f, 0.9f), TextAnchor.MiddleLeft);
        Big = Label(64, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        Center = Label(26, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);

        Button = new GUIStyle(GUI.skin.button)
        {
            fontSize = Mathf.RoundToInt(26 * S),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        Button.normal.background = btnTex; Button.normal.textColor = Color.white;
        Button.hover.background = btnHover; Button.hover.textColor = Color.white;
        Button.active.background = btnOnTex; Button.active.textColor = Color.white;
        ButtonOn = new GUIStyle(Button);
        ButtonOn.normal.background = btnOnTex; ButtonOn.hover.background = btnOnTex;

        Field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(24 * S), alignment = TextAnchor.MiddleLeft };
    }

    static GUIStyle Label(int size, FontStyle fs, Color c, TextAnchor a)
    {
        var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(size * S), fontStyle = fs, alignment = a, wordWrap = true, richText = true };
        st.normal.textColor = c;
        return st;
    }

    public static void Panel(Rect r) => GUI.DrawTexture(r, panelTex);

    public static void Fill(Rect r, Color c)
    {
        var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
    }

    /// Rect in "1080p units", scaled to the screen and centred horizontally.
    public static Rect R(float x, float y, float w, float h)
    {
        float s = S;
        float offsetX = (Screen.width - 1920f * s) * 0.5f;
        float offsetY = (Screen.height - 1080f * s) * 0.5f;
        return new Rect(offsetX + x * s, offsetY + y * s, w * s, h * s);
    }

    public static bool Toggle(Rect r, string text, bool on) => GUI.Button(r, text, on ? ButtonOn : Button);

    public static void Shadowed(Rect r, string text, GUIStyle st, Color c)
    {
        var old = st.normal.textColor;
        st.normal.textColor = new Color(0, 0, 0, c.a * 0.7f);
        GUI.Label(new Rect(r.x + 3 * S, r.y + 3 * S, r.width, r.height), text, st);
        st.normal.textColor = c;
        GUI.Label(r, text, st);
        st.normal.textColor = old;
    }
}
