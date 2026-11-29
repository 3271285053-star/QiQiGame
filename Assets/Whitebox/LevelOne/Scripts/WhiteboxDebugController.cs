using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WhiteboxDebugController : MonoBehaviour
{
    public GameObject routeOverlay;
    public GameObject gridOverlay;
    // The two default proxies are deliberately outside this list.
    public GameObject[] extraProxies = Array.Empty<GameObject>();
    public Transform[] labelAnchors = Array.Empty<Transform>();
    public string[] labelTexts = Array.Empty<string>();
    public Camera sceneCamera;

    private static readonly KeyCode[] Keys = { KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5 };
    private readonly bool[] activeLayers = new bool[5];
    private GUIStyle textStyle;
    private Font labelFont;
    private static readonly Color PanelColor = new Color(0.055f, 0.052f, 0.07f, 0.9f);

    private void OnEnable() => ResetLayers();
    private void OnDisable() => ResetLayers();

    private void ResetLayers()
    {
        Array.Clear(activeLayers, 0, activeLayers.Length);
        if (routeOverlay) routeOverlay.SetActive(false);
        if (gridOverlay) gridOverlay.SetActive(false);
        ShowExtras(false);
    }

    private void Update()
    {
        for (int i = 0; i < Keys.Length; i++)
            if (Input.GetKeyDown(Keys[i]))
                ToggleLayer(i + 1);
    }

    // IDs 1 through 5 correspond to the physical keys and the inspection script.
    public void ToggleLayer(int id)
    {
        if (id < 1 || id > activeLayers.Length)
            return;
        bool active = !activeLayers[id - 1];
        activeLayers[id - 1] = active;
        switch (id)
        {
            case 2:
                if (routeOverlay) routeOverlay.SetActive(active);
                break;
            case 3:
                if (gridOverlay) gridOverlay.SetActive(active);
                break;
            case 5:
                ShowExtras(active);
                break;
        }
    }

    public bool IsLayerEnabled(int id)
    {
        return id >= 1 && id <= activeLayers.Length && activeLayers[id - 1];
    }

    private void ShowExtras(bool active)
    {
        if (extraProxies == null) return;
        foreach (GameObject proxy in extraProxies)
            if (proxy) proxy.SetActive(active);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || (!activeLayers[0] && !activeLayers[3]))
            return;

        int fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.022f), 12, 22);
        if (textStyle == null)
        {
            labelFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 18);
            textStyle = new GUIStyle(GUI.skin.label) { font = labelFont, richText = false,
                alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 3, 3) };
            textStyle.normal.textColor = Color.white;
        }
        textStyle.fontSize = fontSize;

        if (activeLayers[3] && sceneCamera && labelAnchors != null && labelTexts != null)
        {
            int count = Mathf.Min(labelAnchors.Length, labelTexts.Length);
            for (int i = 0; i < count; i++)
            {
                if (!labelAnchors[i] || string.IsNullOrEmpty(labelTexts[i])) continue;
                Vector3 screen = sceneCamera.WorldToScreenPoint(labelAnchors[i].position + Vector3.up * 0.18f);
                if (screen.z <= 0f) continue;
                var label = new GUIContent(labelTexts[i]);
                Vector2 size = textStyle.CalcSize(label);
                float x = Mathf.Clamp(screen.x - size.x / 2f, 0f, Mathf.Max(0f, Screen.width - size.x));
                float y = Mathf.Clamp(Screen.height - screen.y - size.y - 4f, 0f, Mathf.Max(0f, Screen.height - size.y));
                DrawPlaque(new Rect(x, y, size.x, size.y), label);
            }
        }

        if (activeLayers[0])
        {
            var hud = new GUIContent("L1 / ZiTengXiDie / Whitebox V0.1\nMain Path · Nights 1–6  |  PLAY MODE\n"
                + "F2 Route " + State(2) + "   F3 Grid " + State(3)
                + "   F4 Labels " + State(4) + "   F5 Scale " + State(5));
            Vector2 size = textStyle.CalcSize(hud);
            DrawPlaque(new Rect(12f, 12f, size.x, size.y), hud);
        }
    }

    private string State(int id) => IsLayerEnabled(id) ? "ON" : "OFF";

    private void DrawPlaque(Rect bounds, GUIContent content)
    {
        Color original = GUI.color;
        GUI.color = PanelColor;
        GUI.DrawTexture(bounds, Texture2D.whiteTexture);
        GUI.color = original;
        GUI.Label(bounds, content, textStyle);
    }

    private void OnDestroy()
    {
        if (labelFont) Destroy(labelFont);
    }
}
