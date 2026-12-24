using System;
using UnityEngine;

namespace HFFHairPatch
{
    // Transient, non-interactive hint shown only while Alt is held in the F8
    // free-roam camera. It never opens the radial wheel and never reads input;
    // the drivers decide visibility, this helper only paints on Repaint.
    internal static class F8ExpressionHint
    {
        private static readonly string[] FontNames = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" };
        private static Texture2D panelTexture;
        private static int texW;
        private static int texH;
        private static Font uiFont;
        private static int styleKey = -1;
        private static GUIStyle titleStyle;
        private static GUIStyle titleShadowStyle;
        private static GUIStyle currentStyle;
        private static GUIStyle currentShadowStyle;
        private static GUIStyle mainStyle;
        private static GUIStyle mainShadowStyle;
        private static GUIStyle subStyle;
        private static GUIStyle subShadowStyle;

        private static void EnsureStyles(float s)
        {
            int key = Mathf.RoundToInt(s * 100f);
            if (key == styleKey && titleStyle != null) return;
            styleKey = key;
            int baseSize = Mathf.Max(14, Mathf.RoundToInt(24f * s));
            if (uiFont != null) { UnityEngine.Object.Destroy(uiFont); uiFont = null; }
            try { uiFont = Font.CreateDynamicFontFromOSFont(FontNames, baseSize); }
            catch (Exception ex)
            {
                uiFont = null;
                Debug.LogWarning("[HFFHairPatch] F8 expression hint: dynamic OS font unavailable, using default GUI font: " + ex.Message);
            }
            GUIStyle root = new GUIStyle();
            if (uiFont != null) root.font = uiFont;
            root.alignment = TextAnchor.MiddleLeft;
            root.wordWrap = false;
            root.clipping = TextClipping.Overflow;
            root.richText = false;
            root.padding = new RectOffset(0, 0, 0, 0);
            root.margin = new RectOffset(0, 0, 0, 0);

            titleStyle = new GUIStyle(root);
            titleStyle.fontSize = Mathf.Max(15, Mathf.RoundToInt(21f * s));
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.normal.textColor = new Color(1f, 0.82f, 0.93f, 1f);
            titleShadowStyle = new GUIStyle(titleStyle);
            titleShadowStyle.normal.textColor = new Color(0.04f, 0.02f, 0.08f, 0.92f);

            currentStyle = new GUIStyle(root);
            currentStyle.alignment = TextAnchor.MiddleRight;
            currentStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(19f * s));
            currentStyle.fontStyle = FontStyle.Bold;
            currentStyle.normal.textColor = new Color(1f, 0.86f, 0.64f, 1f);
            currentShadowStyle = new GUIStyle(currentStyle);
            currentShadowStyle.normal.textColor = new Color(0.06f, 0.03f, 0.05f, 0.92f);

            mainStyle = new GUIStyle(root);
            mainStyle.fontSize = Mathf.Max(17, Mathf.RoundToInt(23f * s));
            mainStyle.normal.textColor = new Color(1f, 0.98f, 1f, 1f);
            mainShadowStyle = new GUIStyle(mainStyle);
            mainShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.92f);

            subStyle = new GUIStyle(root);
            subStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(18f * s));
            subStyle.normal.textColor = new Color(0.84f, 0.80f, 0.97f, 1f);
            subShadowStyle = new GUIStyle(subStyle);
            subShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.92f);
        }

        private static void EnsureTexture(int w, int h, float s)
        {
            if (panelTexture != null && texW == w && texH == h) return;
            if (panelTexture != null) { UnityEngine.Object.Destroy(panelTexture); panelTexture = null; }
            texW = w; texH = h;
            panelTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            panelTexture.name = "HFFMomoF8ExpressionHintPanel";
            panelTexture.wrapMode = TextureWrapMode.Clamp;
            panelTexture.filterMode = FilterMode.Bilinear;
            panelTexture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] px = new Color32[w * h];
            float radius = 16f * s;
            float halfW = w * 0.5f, halfH = h * 0.5f;
            float edgeAA = Mathf.Max(1f, s);
            float barW = 4.5f * s, barInsetX = 10f * s, barInsetY = 12f * s;
            float barCx = barInsetX + barW * 0.5f;
            Color32 top = new Color32(40, 31, 66, 244);
            Color32 bottom = new Color32(18, 15, 34, 244);
            Color32 border = new Color32(174, 148, 236, 255);
            Color32 accentTop = new Color32(255, 138, 200, 255);
            Color32 accentBottom = new Color32(132, 164, 255, 255);
            for (int y = 0; y < h; y++)
            {
                float fy = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float pxc = x + 0.5f - halfW;
                    float pyc = y + 0.5f - halfH;
                    float qx = Mathf.Abs(pxc) - (halfW - radius);
                    float qy = Mathf.Abs(pyc) - (halfH - radius);
                    float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                    float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float coverage = Mathf.Clamp01(0.5f - dist / edgeAA);
                    if (coverage <= 0f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    float r = Mathf.Lerp(bottom.r, top.r, fy);
                    float g = Mathf.Lerp(bottom.g, top.g, fy);
                    float b = Mathf.Lerp(bottom.b, top.b, fy);
                    float borderBand = 1.2f * s;
                    float bt = Mathf.Clamp01((dist + borderBand) / Mathf.Max(0.75f, 0.9f * s));
                    if (bt > 0f)
                    {
                        r = Mathf.Lerp(r, border.r, bt * 0.72f);
                        g = Mathf.Lerp(g, border.g, bt * 0.72f);
                        b = Mathf.Lerp(b, border.b, bt * 0.72f);
                    }
                    float bxc = x + 0.5f - barCx;
                    float byc = y + 0.5f - halfH;
                    float bqx = Mathf.Abs(bxc) - (barW * 0.5f);
                    float bqy = Mathf.Abs(byc) - (halfH - barInsetY - barW * 0.5f);
                    float box = Mathf.Max(bqx, 0f), boy = Mathf.Max(bqy, 0f);
                    float bdist = Mathf.Sqrt(box * box + boy * boy) + Mathf.Min(Mathf.Max(bqx, bqy), 0f) - barW * 0.5f;
                    float ba = Mathf.Clamp01(0.5f - bdist / edgeAA);
                    if (ba > 0f)
                    {
                        r = Mathf.Lerp(r, Mathf.Lerp(accentBottom.r, accentTop.r, fy), ba);
                        g = Mathf.Lerp(g, Mathf.Lerp(accentBottom.g, accentTop.g, fy), ba);
                        b = Mathf.Lerp(b, Mathf.Lerp(accentBottom.b, accentTop.b, fy), ba);
                    }
                    px[y * w + x] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(coverage * top.a), 0, 255));
                }
            }
            panelTexture.SetPixels32(px);
            panelTexture.Apply(false, false);
        }

        private static void DrawText(Rect r, string text, GUIStyle style, GUIStyle shadow, float s)
        {
            GUI.Label(new Rect(r.x + 1.3f * s, r.y + 1.6f * s, r.width, r.height), text, shadow);
            GUI.Label(r, text, style);
        }

        // Called from the face drivers' OnGUI on Repaint only, and only while
        // FreeRoamCam.allowFreeRoam and the driver's Alt-held flag are true.
        public static void Draw(string currentName)
        {
            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 2.5f);
            int w = Mathf.RoundToInt(560f * s);
            int h = Mathf.RoundToInt(116f * s);
            if (w > Screen.width - 24) w = Mathf.Max(300, Screen.width - 24);
            EnsureStyles(s);
            EnsureTexture(w, h, s);
            float x = Mathf.Round((Screen.width - w) * 0.5f);
            float y = Screen.height - h - Mathf.RoundToInt(66f * s);
            if (y < 8f) y = 8f;
            GUI.DrawTexture(new Rect(x, y, w, h), panelTexture, ScaleMode.StretchToFill, true);
            float padL = 31f * s;
            float padR = 24f * s;
            float tx = x + padL;
            float tw = w - padL - padR;
            DrawText(new Rect(tx, y + 11f * s, tw * 0.62f, 28f * s), "F8 自由视角 · 表情切换", titleStyle, titleShadowStyle, s);
            if (!string.IsNullOrEmpty(currentName))
            {
                float curW = 230f * s;
                DrawText(new Rect(x + w - padR - curW, y + 11f * s, curW, 28f * s), "当前：" + currentName, currentStyle, currentShadowStyle, s);
            }
            DrawText(new Rect(tx, y + 40f * s, tw, 32f * s), "鼠标左键：上一个　·　鼠标右键：下一个", mainStyle, mainShadowStyle, s);
            DrawText(new Rect(tx, y + 79f * s, tw, 24f * s), "松开 Alt 关闭　·　滚轮仍用于镜头", subStyle, subShadowStyle, s);
        }
    }
}
