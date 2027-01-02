using System;
using System.Reflection;
using UnityEngine;

namespace HFFHairPatch
{
    // Lightweight IMGUI card shown on the main menu and the customization pages.
    // It draws on Repaint events; only the bottom-right physics pill and the top-right
    // "不再提示" pill are interactive regions (everything else passes input through untouched).
    // The card never shows during gameplay. Purpose: new players can find where the
    // downloaded HFFMomo models are selected, how expressions are switched, and
    // can pause/resume optional hair/tail physics (also F11 from anywhere).
    // Clicking "不再提示" persists guideHintDisabled=true locally and hides this card from then on.
    // Stage detection is event-driven: read MenuSystem.instance.activeMenu (the menu the game
    // itself activated). No FindObjectOfType/scene scan is performed, especially outside menus.
    public sealed class PlayerGuideHint : MonoBehaviour
    {
        private const string ExpressionLine = "换表情（Kipfel / Q版gimine）｜普通视角：Alt+滚轮";
        private const string ExpressionLine2 = "F8 自由视角：Alt+鼠标左键 上一个 · Alt+鼠标右键 下一个";
        private const string WarningLine = "注意：使用模型后不要点击「涂色」，否则会卡死。";
        private const string CreditLine = "HFFMomo 由 墨墨、六六、灰灰 共同维护";
        // Overall card size factor relative to the original 800px-wide layout.
        // 0.75 => 600px wide @1080p, fonts and horizontal padding shrink proportionally.
        private const float CardScale = 0.75f;
        // User feedback: keep the compact 600x204 card at 1080p, but lift the whole card upward.
        // Base layout is 272 tall (600x204 at 1080p, unchanged). Bottom offset 88*s => 66px at 1080p
        // instead of the old 26px, so the card is lifted by 40px without changing its height or fonts.
        private const float CardHeight = 272f;
        private const float CardBottomOffset = 88f;
        private const float ToggleWidth = 246f;
        private const float ToggleHeight = 32f;
        private const float DismissWidth = 124f;
        private static readonly string[] FontNames = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" };
        private static readonly FieldInfo MenuSystemActiveMenuField = typeof(MenuSystem).GetField("activeMenu", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private Texture2D cardTexture;
        private int texW;
        private int texH;
        private Font uiFont;
        private int styleKey = -1;
        private GUIStyle titleStyle;
        private GUIStyle titleShadowStyle;
        private GUIStyle lineStyle;
        private GUIStyle lineShadowStyle;
        private GUIStyle subStyle;
        private GUIStyle subShadowStyle;
        private GUIStyle warnStyle;
        private GUIStyle warnShadowStyle;
        private GUIStyle creditStyle;
        private GUIStyle creditShadowStyle;
        private GUIStyle buttonRunStyle;
        private GUIStyle buttonResumeStyle;
        private GUIStyle buttonShadowStyle;
        private GUIStyle buttonDismissStyle;
        private GUIStyle buttonDismissShadowStyle;
        private Texture2D btnRunNormal, btnRunHover, btnResumeNormal, btnResumeHover;
        private int btnTexW, btnTexH;
        private Texture2D btnDismissNormal, btnDismissHover;
        private int dismissTexW, dismissTexH;
        private Texture2D toastTexture;
        private int toastTexW, toastTexH;
        private Font toastFont;
        private GUIStyle toastStyle, toastShadowStyle;
        private int toastStyleKey = -1;
        private string toastText = "";
        private float toastUntil;
        private bool loggedFirstShow;

        public void Initialize()
        {
            Debug.Log("[HFFMomo.Extension] Player guide hint ready (menu card: model path + expression controls + paint warning + maintainer credit + physics pause/resume button/F11 + dismiss/do-not-show button).");
        }

        // 1 = main menu, 2 = customization root (定制角色), 3 = edit menu (编辑角色).
        // 0 = hidden (in game, pause menu, model list page, transitions).
        internal static int DetectStage()
        {
            // O(1) state lookup only. In gameplay/pause MenuSystem.state is not MainMenu,
            // so we return before touching activeMenu or scanning the scene at all.
            MenuSystem ms = MenuSystem.instance;
            if (ms == null || ms.state != MenuSystemState.MainMenu) return 0;
            if (MenuSystemActiveMenuField == null) return 0;
            MenuTransition active = MenuSystemActiveMenuField.GetValue(ms) as MenuTransition;
            if (active == null) return 0;
            if (active is CustomizationSelectModelMenu) return 0;
            if (active is CustomizationEditMenu) return 3;
            if (active is CustomizationRootMenu) return 2;
            if (active is MainMenu) return 1;
            return 0;
        }

        private void EnsureStyles(float s)
        {
            int key = Mathf.RoundToInt(s * 100f);
            if (key == styleKey && titleStyle != null) return;
            styleKey = key;
            int baseSize = Mathf.Max(18, Mathf.RoundToInt(28f * s));
            if (uiFont != null) { UnityEngine.Object.Destroy(uiFont); uiFont = null; }
            try { uiFont = Font.CreateDynamicFontFromOSFont(FontNames, baseSize); }
            catch (Exception ex)
            {
                uiFont = null;
                Debug.LogWarning("[HFFMomo.Extension] Player guide hint: dynamic OS font unavailable, using default GUI font: " + ex.Message);
            }
            GUIStyle root = new GUIStyle();
            if (uiFont != null) root.font = uiFont;
            root.alignment = TextAnchor.UpperLeft;
            root.wordWrap = false;
            root.clipping = TextClipping.Overflow;
            root.richText = false;
            root.padding = new RectOffset(0, 0, 0, 0);
            root.margin = new RectOffset(0, 0, 0, 0);

            titleStyle = new GUIStyle(root);
            titleStyle.fontSize = Mathf.Max(15, Mathf.RoundToInt(22f * s));
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.normal.textColor = new Color(1f, 0.82f, 0.93f, 1f);
            titleShadowStyle = new GUIStyle(titleStyle);
            titleShadowStyle.normal.textColor = new Color(0.04f, 0.02f, 0.08f, 0.9f);

            lineStyle = new GUIStyle(root);
            lineStyle.fontSize = Mathf.Max(17, Mathf.RoundToInt(26f * s));
            lineStyle.normal.textColor = new Color(1f, 0.98f, 1f, 1f);
            lineShadowStyle = new GUIStyle(lineStyle);
            lineShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);

            subStyle = new GUIStyle(root);
            subStyle.fontSize = Mathf.Max(15, Mathf.RoundToInt(22.5f * s));
            subStyle.normal.textColor = new Color(0.84f, 0.80f, 0.97f, 1f);
            subShadowStyle = new GUIStyle(subStyle);
            subShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);

            warnStyle = new GUIStyle(root);
            warnStyle.fontSize = Mathf.Max(16, Mathf.RoundToInt(23f * s));
            warnStyle.fontStyle = FontStyle.Bold;
            warnStyle.normal.textColor = new Color(1f, 0.73f, 0.42f, 1f);
            warnShadowStyle = new GUIStyle(warnStyle);
            warnShadowStyle.normal.textColor = new Color(0.08f, 0.02f, 0.04f, 0.95f);

            creditStyle = new GUIStyle(root);
            creditStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(19f * s));
            creditStyle.normal.textColor = new Color(0.72f, 0.69f, 0.84f, 1f);
            creditShadowStyle = new GUIStyle(creditStyle);
            creditShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);

            int buttonFont = Mathf.Max(14, Mathf.RoundToInt(21f * s));
            buttonRunStyle = new GUIStyle(root);
            buttonRunStyle.fontSize = buttonFont;
            buttonRunStyle.fontStyle = FontStyle.Bold;
            buttonRunStyle.alignment = TextAnchor.MiddleCenter;
            buttonRunStyle.wordWrap = false;
            buttonRunStyle.clipping = TextClipping.Overflow;
            buttonRunStyle.normal.textColor = new Color(0.95f, 0.93f, 1f, 1f);
            buttonResumeStyle = new GUIStyle(buttonRunStyle);
            buttonResumeStyle.normal.textColor = new Color(1f, 0.91f, 0.72f, 1f);
            buttonShadowStyle = new GUIStyle(buttonRunStyle);
            buttonShadowStyle.normal.textColor = new Color(0.05f, 0.03f, 0.08f, 0.95f);

            buttonDismissStyle = new GUIStyle(buttonRunStyle);
            buttonDismissStyle.fontStyle = FontStyle.Normal;
            buttonDismissStyle.normal.textColor = new Color(0.82f, 0.80f, 0.92f, 1f);
            buttonDismissShadowStyle = new GUIStyle(buttonDismissStyle);
            buttonDismissShadowStyle.normal.textColor = new Color(0.05f, 0.03f, 0.08f, 0.95f);
        }

        private void EnsureToastStyle(float ts)
        {
            int key = Mathf.RoundToInt(ts * 100f);
            if (key == toastStyleKey && toastStyle != null) return;
            toastStyleKey = key;
            int baseSize = Mathf.Max(20, Mathf.RoundToInt(34f * ts));
            if (toastFont != null) { UnityEngine.Object.Destroy(toastFont); toastFont = null; }
            try { toastFont = Font.CreateDynamicFontFromOSFont(FontNames, baseSize); }
            catch (Exception) { toastFont = null; }
            toastStyle = new GUIStyle();
            if (toastFont != null) toastStyle.font = toastFont;
            toastStyle.fontSize = Mathf.Max(17, Mathf.RoundToInt(25f * ts));
            toastStyle.fontStyle = FontStyle.Bold;
            toastStyle.alignment = TextAnchor.MiddleCenter;
            toastStyle.wordWrap = false;
            toastStyle.clipping = TextClipping.Overflow;
            toastStyle.padding = new RectOffset(0, 0, 0, 0);
            toastStyle.margin = new RectOffset(0, 0, 0, 0);
            toastStyle.normal.textColor = new Color(1f, 0.97f, 0.9f, 1f);
            toastShadowStyle = new GUIStyle(toastStyle);
            toastShadowStyle.normal.textColor = new Color(0.05f, 0.03f, 0.08f, 0.95f);
        }

        private static Texture2D BuildPillTexture(int w, int h, float radius, Color32 top, Color32 bottom, Color32 border, float borderBand)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "HFFMomoPill";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] px = new Color32[w * h];
            float halfW = w * 0.5f, halfH = h * 0.5f;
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
                    float coverage = Mathf.Clamp01(0.5f - dist);
                    if (coverage <= 0f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    float r = Mathf.Lerp(bottom.r, top.r, fy);
                    float g = Mathf.Lerp(bottom.g, top.g, fy);
                    float b = Mathf.Lerp(bottom.b, top.b, fy);
                    float bt = Mathf.Clamp01((dist + borderBand) / Mathf.Max(0.75f, borderBand));
                    if (bt > 0f)
                    {
                        float k = bt * 0.86f;
                        r = Mathf.Lerp(r, border.r, k);
                        g = Mathf.Lerp(g, border.g, k);
                        b = Mathf.Lerp(b, border.b, k);
                    }
                    int alpha = Mathf.RoundToInt(coverage * Mathf.Lerp(bottom.a, top.a, fy));
                    px[y * w + x] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), (byte)Mathf.Clamp(alpha, 0, 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void DestroyButtonTextures()
        {
            if (btnRunNormal != null) { UnityEngine.Object.Destroy(btnRunNormal); btnRunNormal = null; }
            if (btnRunHover != null) { UnityEngine.Object.Destroy(btnRunHover); btnRunHover = null; }
            if (btnResumeNormal != null) { UnityEngine.Object.Destroy(btnResumeNormal); btnResumeNormal = null; }
            if (btnResumeHover != null) { UnityEngine.Object.Destroy(btnResumeHover); btnResumeHover = null; }
            if (btnDismissNormal != null) { UnityEngine.Object.Destroy(btnDismissNormal); btnDismissNormal = null; }
            if (btnDismissHover != null) { UnityEngine.Object.Destroy(btnDismissHover); btnDismissHover = null; }
            btnTexW = 0; btnTexH = 0; dismissTexW = 0; dismissTexH = 0;
        }

        private void EnsureToggleTextures(float s)
        {
            int bw = Mathf.Max(80, Mathf.RoundToInt(ToggleWidth * s));
            int bh = Mathf.Max(18, Mathf.RoundToInt(ToggleHeight * s));
            int dw = Mathf.Max(64, Mathf.RoundToInt(DismissWidth * s));
            int dh = Mathf.Max(20, Mathf.RoundToInt(ToggleHeight * s));
            bool physicsOk = btnRunNormal != null && btnTexW == bw && btnTexH == bh;
            bool dismissOk = btnDismissNormal != null && dismissTexW == dw && dismissTexH == dh;
            if (physicsOk && dismissOk) return;
            DestroyButtonTextures();
            btnTexW = bw; btnTexH = bh;
            float radius = bh * 0.5f;
            float bb = Mathf.Max(0.8f, 1.1f * s);
            // Running: cool violet pill, action = pause. Paused: warm amber pill, action = resume.
            btnRunNormal = BuildPillTexture(bw, bh, radius, new Color32(55, 46, 96, 244), new Color32(33, 28, 63, 244), new Color32(138, 122, 206, 255), bb);
            btnRunHover = BuildPillTexture(bw, bh, radius, new Color32(78, 64, 132, 248), new Color32(46, 38, 88, 248), new Color32(214, 184, 255, 255), bb);
            btnResumeNormal = BuildPillTexture(bw, bh, radius, new Color32(122, 74, 42, 248), new Color32(80, 48, 29, 248), new Color32(255, 190, 108, 255), bb);
            btnResumeHover = BuildPillTexture(bw, bh, radius, new Color32(154, 96, 50, 250), new Color32(100, 62, 35, 250), new Color32(255, 224, 160, 255), bb);
            // Secondary top-right "不再提示" pill: quieter slate-violet, brighter on hover.
            btnDismissNormal = BuildPillTexture(dw, dh, dh * 0.5f, new Color32(48, 42, 76, 238), new Color32(30, 26, 52, 238), new Color32(96, 88, 140, 255), bb);
            btnDismissHover = BuildPillTexture(dw, dh, dh * 0.5f, new Color32(72, 64, 110, 246), new Color32(44, 38, 74, 246), new Color32(170, 156, 228, 255), bb);
            dismissTexW = dw; dismissTexH = dh;
        }

        private void EnsureToastTexture(float ts)
        {
            int w = Mathf.Max(220, Mathf.RoundToInt(380f * ts));
            int h = Mathf.Max(30, Mathf.RoundToInt(48f * ts));
            if (toastTexture != null && toastTexW == w && toastTexH == h) return;
            if (toastTexture != null) { UnityEngine.Object.Destroy(toastTexture); toastTexture = null; }
            toastTexW = w; toastTexH = h;
            toastTexture = BuildPillTexture(w, h, h * 0.5f, new Color32(46, 37, 76, 246), new Color32(24, 20, 45, 246), new Color32(255, 190, 108, 235), Mathf.Max(0.8f, 1.2f * ts));
        }

        private void EnsureTexture(int w, int h, float s)
        {
            if (cardTexture != null && texW == w && texH == h) return;
            if (cardTexture != null) { UnityEngine.Object.Destroy(cardTexture); cardTexture = null; }
            texW = w; texH = h;
            cardTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            cardTexture.name = "HFFMomoPlayerGuideCard";
            cardTexture.wrapMode = TextureWrapMode.Clamp;
            cardTexture.filterMode = FilterMode.Bilinear;
            cardTexture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] px = new Color32[w * h];
            float radius = 18f * s;
            float halfW = w * 0.5f, halfH = h * 0.5f;
            float edgeAA = Mathf.Max(1f, s);
            float barW = 6f * s, barInsetX = 12f * s, barInsetY = 17f * s;
            float barCx = barInsetX + barW * 0.5f;
            Color32 top = new Color32(39, 31, 64, 242);
            Color32 bottom = new Color32(20, 17, 35, 242);
            Color32 border = new Color32(158, 132, 228, 255);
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
                    float borderBand = 1.25f * s;
                    float bt = Mathf.Clamp01((dist + borderBand) / Mathf.Max(0.75f, 0.9f * s));
                    if (bt > 0f)
                    {
                        r = Mathf.Lerp(r, border.r, bt * 0.72f);
                        g = Mathf.Lerp(g, border.g, bt * 0.72f);
                        b = Mathf.Lerp(b, border.b, bt * 0.72f);
                    }
                    // Rounded vertical accent bar on the left edge: pink to periwinkle.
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
            cardTexture.SetPixels32(px);
            cardTexture.Apply(false, false);
        }

        private static void DrawText(Rect r, string text, GUIStyle style, GUIStyle shadow, float s)
        {
            Rect sr = new Rect(r.x + 1.4f * s, r.y + 1.8f * s, r.width, r.height);
            GUI.Label(sr, text, shadow);
            GUI.Label(r, text, style);
        }

        private void Update()
        {
            try { HFFMomo.Extension.ExtensionModelInstaller.PumpLogs(); }
            catch { }
            if (Input.GetKeyDown(KeyCode.F11))
            {
                bool enabledNow = RuntimePerformanceMode.TogglePhysics("F11");
                ShowToast(enabledNow);
            }
        }

        private void ShowToast(bool physicsEnabledNow)
        {
            ShowToastMessage(physicsEnabledNow ? "物理解算已恢复 · F11 暂停" : "物理解算已暂停 · F11 恢复");
        }

        private void ShowToastMessage(string message)
        {
            toastText = message;
            toastUntil = Time.unscaledTime + 2.6f;
        }

        private void DrawToast(float ts)
        {
            EnsureToastStyle(ts);
            EnsureToastTexture(ts);
            float tw = 380f * ts;
            float th = 48f * ts;
            float x = (Screen.width - tw) * 0.5f;
            float y = Screen.height - th - 196f * ts; // above the F8 expression hint area
            if (x < 8f) x = 8f;
            if (y < 8f) y = 8f;
            Rect r = new Rect(x, y, tw, th);
            GUI.DrawTexture(r, toastTexture, ScaleMode.StretchToFill, true);
            GUI.Label(new Rect(r.x + 1.3f * ts, r.y + 1.6f * ts, r.width, r.height), toastText, toastShadowStyle);
            GUI.Label(r, toastText, toastStyle);
        }

        private void OnGUI()
        {
            Event evt = Event.current;
            if (evt == null) return;
            float baseS = Mathf.Clamp(Screen.height / 1080f, 0.72f, 2.5f);
            // Transient confirmation for the F11 hotkey; also visible in game and in F8 view.
            if (evt.type == EventType.Repaint && !string.IsNullOrEmpty(toastText))
            {
                if (Time.unscaledTime < toastUntil) DrawToast(baseS);
                else toastText = "";
            }
            if (evt.type != EventType.Repaint && evt.type != EventType.MouseDown) return;
            // Player chose "不再提示": local persisted preference, keep only F11/toast functioning.
            if (RuntimePerformanceMode.GuideHintDisabled) return;
            // No polling and no FindObjectOfType<T>: outside the game's MainMenu state this
            // returns immediately; inside menus the game's own activeMenu reference tells the page.
            int stage;
            try { stage = DetectStage(); }
            catch { return; }
            if (stage <= 0) return;
            if (Screen.width < 640 || Screen.height < 360) return;
            float s = baseS * CardScale;
            int w = Mathf.RoundToInt(800f * s);
            int h = Mathf.RoundToInt(CardHeight * s);
            int maxW = Screen.width - 24;
            if (w > maxW) w = Mathf.Max(320, maxW);
            float marginX = Mathf.RoundToInt(34f * s);
            float marginBottom = Mathf.RoundToInt(CardBottomOffset * s);
            float x = Screen.width - w - marginX;
            float y = Screen.height - h - marginBottom;
            if (x < 8f) x = 8f;
            if (y < 8f) y = 8f;
            float padL = 38f * s;
            float tx = x + padL;
            float tw = w - padL - 20f * s;
            // Compact six-line layout (same as the earlier 272-base card), but the whole card sits higher.
            float ty = y + 18f * s;
            float creditY = y + 226f * s;
            Rect buttonRect = new Rect(x + w - 20f * s - ToggleWidth * s, creditY - 3f * s, ToggleWidth * s, ToggleHeight * s);
            int dismissW = Mathf.Max(64, Mathf.RoundToInt(DismissWidth * s));
            int dismissH = Mathf.Max(20, Mathf.RoundToInt(ToggleHeight * s));
            // Top-right of the title row, well clear of the title and of the bottom physics pill.
            Rect dismissRect = new Rect(x + w - 20f * s - dismissW, y + 13f * s, dismissW, dismissH);
            bool repaint = evt.type == EventType.Repaint;

            if (repaint)
            {
                EnsureStyles(s);
                EnsureTexture(w, h, s);
                EnsureToggleTextures(s);
                GUI.DrawTexture(new Rect(x, y, w, h), cardTexture, ScaleMode.StretchToFill, true);

                string title;
                string line1;
                if (stage == 1)
                {
                    title = "HFFMomo 模型提示";
                    line1 = "找模型：主界面 →「定制」→「编辑」→「模型」";
                }
                else if (stage == 2)
                {
                    title = "HFFMomo 选模型";
                    line1 = "下一步：点击「编辑」→「模型」，选择已下载的模型";
                }
                else
                {
                    title = "HFFMomo 选模型";
                    line1 = "下一步：点击「模型」，选择已下载的 HFFMomo 模型";
                }
                DrawText(new Rect(tx, ty, tw, 36f * s), title, titleStyle, titleShadowStyle, s);
                ty += 36f * s + 4f * s;
                DrawText(new Rect(tx, ty, tw, 40f * s), line1, lineStyle, lineShadowStyle, s);
                ty += 40f * s + 4f * s;
                DrawText(new Rect(tx, ty, tw, 36f * s), ExpressionLine, subStyle, subShadowStyle, s);
                ty += 36f * s + 4f * s;
                DrawText(new Rect(tx, ty, tw, 36f * s), ExpressionLine2, subStyle, subShadowStyle, s);
                ty += 36f * s + 4f * s;
                DrawText(new Rect(tx, ty, tw, 38f * s), WarningLine, warnStyle, warnShadowStyle, s);
                ty += 38f * s + 6f * s;
                DrawText(new Rect(tx, ty, tw, 26f * s), CreditLine, creditStyle, creditShadowStyle, s);

                bool hover = buttonRect.Contains(evt.mousePosition);
                bool physicsOn = RuntimePerformanceMode.PhysicsEnabled;
                Texture2D buttonTex = physicsOn ? (hover ? btnRunHover : btnRunNormal) : (hover ? btnResumeHover : btnResumeNormal);
                GUI.DrawTexture(buttonRect, buttonTex, ScaleMode.StretchToFill, true);
                string buttonLabel = physicsOn ? "暂停物理解算 · F11" : "恢复物理解算 · F11";
                GUIStyle buttonStyle = physicsOn ? buttonRunStyle : buttonResumeStyle;
                GUI.Label(new Rect(buttonRect.x + 1.2f * s, buttonRect.y + 1.5f * s, buttonRect.width, buttonRect.height), buttonLabel, buttonShadowStyle);
                GUI.Label(buttonRect, buttonLabel, buttonStyle);

                bool dismissHover = dismissRect.Contains(evt.mousePosition);
                GUI.DrawTexture(dismissRect, dismissHover ? btnDismissHover : btnDismissNormal, ScaleMode.StretchToFill, true);
                string dismissLabel = "不再提示";
                GUI.Label(new Rect(dismissRect.x + 1.2f * s, dismissRect.y + 1.5f * s, dismissRect.width, dismissRect.height), dismissLabel, buttonDismissShadowStyle);
                GUI.Label(dismissRect, dismissLabel, buttonDismissStyle);
            }
            else if (evt.button == 0)
            {
                if (buttonRect.Contains(evt.mousePosition))
                {
                    bool enabledNow = RuntimePerformanceMode.TogglePhysics("guide-button");
                    ShowToast(enabledNow);
                    evt.Use();
                    return;
                }
                if (dismissRect.Contains(evt.mousePosition))
                {
                    RuntimePerformanceMode.DismissGuideHint("guide-dismiss-button");
                    ShowToastMessage("提示已关闭 · 不再自动显示");
                    evt.Use();
                    return;
                }
            }

            if (repaint && !loggedFirstShow)
            {
                loggedFirstShow = true;
                Debug.Log("[HFFMomo.Extension] Player guide hint shown (stage=" + stage + ").");
            }
        }

        private void OnDestroy()
        {
            if (cardTexture != null) { UnityEngine.Object.Destroy(cardTexture); cardTexture = null; }
            if (uiFont != null) { UnityEngine.Object.Destroy(uiFont); uiFont = null; }
            if (toastFont != null) { UnityEngine.Object.Destroy(toastFont); toastFont = null; }
            if (toastTexture != null) { UnityEngine.Object.Destroy(toastTexture); toastTexture = null; }
            DestroyButtonTextures();
            titleStyle = null; titleShadowStyle = null; lineStyle = null; lineShadowStyle = null; subStyle = null; subShadowStyle = null;
            warnStyle = null; warnShadowStyle = null; creditStyle = null; creditShadowStyle = null;
            buttonRunStyle = null; buttonResumeStyle = null; buttonShadowStyle = null;
            buttonDismissStyle = null; buttonDismissShadowStyle = null;
            toastStyle = null; toastShadowStyle = null; toastStyleKey = -1;
        }
    }
}
