using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using HFFMomo.Extension;

namespace HFFHairPatch
{
    // Menu-only on-demand model download card. Startup only checks Kipfel (ExtensionModelInstaller);
    // this card lists the other enabled optional models from ModelStaging\model-status.tsv and queues
    // one hash-verified background staging job only when the player clicks Download/Update/Retry.
    // It never downloads anything automatically, never hot-swaps a live model, and is completely
    // inert outside the main menu / customization pages (no scanning during gameplay).
    public sealed class ModelDownloadCard : MonoBehaviour
    {
        private const float CardScale = 0.75f;
        private const float CardWidth = 800f;
        private const float CardHeight = 600f;
        private const float RowHeight = 66f;
        private const float RowGap = 8f;
        private const float RowStartY = 162f;
        private const float FooterY = 540f;
        private const int PageSize = 5;
        private static readonly string[] FontNames = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" };

        private sealed class ModelEntry
        {
            public string Id;
            public string Title;
            public string Author;
            public long SizeBytes;
            public bool Installed;
            public bool Pending;
            public bool Required;
        }

        private readonly List<ModelEntry> entries = new List<ModelEntry>();
        private readonly Dictionary<string, string> lastJobStates = new Dictionary<string, string>();
        private readonly Dictionary<string, Texture2D> pillCache = new Dictionary<string, Texture2D>();

        private Font uiFont;
        private int styleKey = -1;
        private GUIStyle titleStyle, titleShadowStyle;
        private GUIStyle subtitleStyle, subtitleShadowStyle;
        private GUIStyle noticeStyle, noticeShadowStyle;
        private GUIStyle rowTitleStyle, rowTitleShadowStyle;
        private GUIStyle rowMetaStyle, rowMetaShadowStyle;
        private GUIStyle buttonStyle, buttonShadowStyle;
        private GUIStyle footerStyle, footerShadowStyle;
        private GUIStyle emptyStyle, emptyShadowStyle;

        private bool collapsed;
        private int page;
        private bool hasStatusSnapshot;
        private string statusError;
        private float nextStatusReload;
        private string noticeText = "";
        private int noticeKind;
        private bool loggedFirstShow;

        public void Initialize()
        {
            nextStatusReload = 0f;
            Debug.Log("[HFFMomo.Extension] On-demand model download card ready (menu only; startup syncs Kipfel only; optional models download only when clicked; new files activate on next launch).");
        }

        private static GUIStyle MakeStyle(GUIStyle root, int size, FontStyle fontStyle, Color color, TextAnchor anchor, TextClipping clip)
        {
            GUIStyle st = new GUIStyle(root);
            st.fontSize = size;
            st.fontStyle = fontStyle;
            st.alignment = anchor;
            st.clipping = clip;
            st.normal.textColor = color;
            return st;
        }

        private void EnsureStyles(float s)
        {
            int key = Mathf.RoundToInt(s * 100f);
            if (key == styleKey && titleStyle != null) return;
            if (key != styleKey)
            {
                DestroyPillCache();
                if (uiFont != null) { UnityEngine.Object.Destroy(uiFont); uiFont = null; }
            }
            styleKey = key;
            int baseSize = Mathf.Max(18, Mathf.RoundToInt(27f * s));
            if (uiFont == null)
            {
                try { uiFont = Font.CreateDynamicFontFromOSFont(FontNames, baseSize); }
                catch (Exception ex)
                {
                    uiFont = null;
                    Debug.LogWarning("[HFFMomo.Extension] Model card: dynamic OS font unavailable, using default GUI font: " + ex.Message);
                }
            }
            GUIStyle root = new GUIStyle();
            if (uiFont != null) root.font = uiFont;
            root.alignment = TextAnchor.UpperLeft;
            root.wordWrap = false;
            root.richText = false;
            root.clipping = TextClipping.Clip;
            root.padding = new RectOffset(0, 0, 0, 0);
            root.margin = new RectOffset(0, 0, 0, 0);

            titleStyle = MakeStyle(root, Mathf.Max(18, Mathf.RoundToInt(30f * s)), FontStyle.Bold, new Color(1f, 0.82f, 0.93f, 1f), TextAnchor.UpperLeft, TextClipping.Clip);
            titleShadowStyle = new GUIStyle(titleStyle); titleShadowStyle.normal.textColor = new Color(0.04f, 0.02f, 0.08f, 0.9f);

            subtitleStyle = MakeStyle(root, Mathf.Max(12, Mathf.RoundToInt(20f * s)), FontStyle.Normal, new Color(0.84f, 0.80f, 0.97f, 1f), TextAnchor.UpperLeft, TextClipping.Clip);
            subtitleShadowStyle = new GUIStyle(subtitleStyle); subtitleShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);

            noticeStyle = MakeStyle(root, Mathf.Max(14, Mathf.RoundToInt(20.5f * s)), FontStyle.Bold, new Color(0.96f, 0.90f, 0.74f, 1f), TextAnchor.UpperLeft, TextClipping.Clip);
            noticeShadowStyle = new GUIStyle(noticeStyle); noticeShadowStyle.normal.textColor = new Color(0.04f, 0.02f, 0.07f, 0.92f);

            rowTitleStyle = MakeStyle(root, Mathf.Max(14, Mathf.RoundToInt(23f * s)), FontStyle.Bold, new Color(1f, 0.98f, 1f, 1f), TextAnchor.UpperLeft, TextClipping.Clip);
            rowTitleShadowStyle = new GUIStyle(rowTitleStyle); rowTitleShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);

            rowMetaStyle = MakeStyle(root, Mathf.Max(12, Mathf.RoundToInt(16f * s)), FontStyle.Normal, new Color(0.72f, 0.69f, 0.84f, 1f), TextAnchor.UpperLeft, TextClipping.Clip);
            rowMetaShadowStyle = new GUIStyle(rowMetaStyle); rowMetaShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);

            buttonStyle = MakeStyle(root, Mathf.Max(14, Mathf.RoundToInt(20f * s)), FontStyle.Bold, new Color(0.97f, 0.95f, 1f, 1f), TextAnchor.MiddleCenter, TextClipping.Clip);
            buttonShadowStyle = new GUIStyle(buttonStyle); buttonShadowStyle.normal.textColor = new Color(0.05f, 0.03f, 0.08f, 0.95f);

            footerStyle = MakeStyle(root, Mathf.Max(12, Mathf.RoundToInt(19f * s)), FontStyle.Normal, new Color(0.84f, 0.80f, 0.97f, 1f), TextAnchor.MiddleLeft, TextClipping.Clip);
            footerShadowStyle = new GUIStyle(footerStyle); footerShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);

            emptyStyle = MakeStyle(root, Mathf.Max(15, Mathf.RoundToInt(22f * s)), FontStyle.Normal, new Color(0.75f, 0.72f, 0.88f, 1f), TextAnchor.MiddleCenter, TextClipping.Clip);
            emptyShadowStyle = new GUIStyle(emptyStyle); emptyShadowStyle.normal.textColor = new Color(0.03f, 0.02f, 0.06f, 0.9f);
        }

        private static void GetPalette(int palette, out Color32 top, out Color32 bottom, out Color32 border)
        {
            switch (palette)
            {
                case 0: top = new Color32(72, 55, 142, 248); bottom = new Color32(44, 33, 94, 248); border = new Color32(154, 135, 240, 255); break; // action normal
                case 1: top = new Color32(92, 72, 172, 250); bottom = new Color32(56, 43, 116, 250); border = new Color32(214, 196, 255, 255); break; // action hover
                case 2: top = new Color32(38, 82, 142, 248); bottom = new Color32(24, 50, 92, 248); border = new Color32(106, 184, 255, 255); break; // update normal
                case 3: top = new Color32(52, 108, 176, 250); bottom = new Color32(32, 68, 124, 250); border = new Color32(164, 216, 255, 255); break; // update hover
                case 4: top = new Color32(122, 74, 42, 248); bottom = new Color32(80, 48, 29, 248); border = new Color32(255, 190, 108, 255); break; // retry normal
                case 5: top = new Color32(154, 96, 50, 250); bottom = new Color32(100, 62, 35, 250); border = new Color32(255, 224, 160, 255); break; // retry hover
                case 6: top = new Color32(52, 48, 76, 240); bottom = new Color32(34, 32, 54, 240); border = new Color32(104, 96, 146, 255); break; // busy / disabled
                case 7: top = new Color32(29, 94, 88, 248); bottom = new Color32(18, 58, 60, 248); border = new Color32(96, 214, 190, 255); break; // pending ready
                case 8: top = new Color32(48, 42, 76, 238); bottom = new Color32(30, 26, 52, 238); border = new Color32(96, 88, 140, 255); break; // neutral normal
                case 9: top = new Color32(72, 64, 110, 246); bottom = new Color32(44, 38, 74, 246); border = new Color32(170, 156, 228, 255); break; // neutral hover
                case 10: top = new Color32(36, 30, 58, 205); bottom = new Color32(24, 20, 42, 205); border = new Color32(78, 68, 120, 255); break; // row background
                case 11: top = new Color32(255, 138, 200, 255); bottom = new Color32(132, 164, 255, 255); border = new Color32(255, 180, 230, 255); break; // accent
                default: top = new Color32(39, 31, 64, 244); bottom = new Color32(20, 17, 35, 244); border = new Color32(158, 132, 228, 255); break; // card background
            }
        }

        private static Texture2D BuildPillTexture(int w, int h, float radius, Color32 top, Color32 bottom, Color32 border, float borderBand)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "HFFMomoModelCardPill";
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
                    Color bc = bottom, tc = top, br = border;
                    float r = Mathf.Lerp(bc.r, tc.r, fy);
                    float g = Mathf.Lerp(bc.g, tc.g, fy);
                    float b = Mathf.Lerp(bc.b, tc.b, fy);
                    float bt = Mathf.Clamp01((dist + borderBand) / Mathf.Max(0.75f, borderBand));
                    if (bt > 0f)
                    {
                        float k = bt * 0.86f;
                        r = Mathf.Lerp(r, br.r, k);
                        g = Mathf.Lerp(g, br.g, k);
                        b = Mathf.Lerp(b, br.b, k);
                    }
                    int alpha = Mathf.RoundToInt(coverage * Mathf.Lerp(bc.a, tc.a, fy));
                    px[y * w + x] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), (byte)Mathf.Clamp(alpha, 0, 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void DrawPill(Rect rect, int palette, float borderBand, float radius)
        {
            int w = Mathf.Max(2, Mathf.RoundToInt(rect.width));
            int h = Mathf.Max(2, Mathf.RoundToInt(rect.height));
            string key = w.ToString() + "x" + h.ToString() + "_" + palette.ToString() + "_" + Mathf.RoundToInt(radius * 10f).ToString() + "_" + Mathf.RoundToInt(borderBand * 100f).ToString();
            Texture2D tex;
            if (!pillCache.TryGetValue(key, out tex))
            {
                Color32 top, bottom, border;
                GetPalette(palette, out top, out bottom, out border);
                tex = BuildPillTexture(w, h, radius, top, bottom, border, borderBand);
                tex.name = "HFFMomoModelCardPill_" + palette.ToString();
                pillCache[key] = tex;
            }
            GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, true);
        }

        private void DestroyPillCache()
        {
            foreach (KeyValuePair<string, Texture2D> kv in pillCache)
            {
                if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
            }
            pillCache.Clear();
        }

        private static void DrawText(Rect r, string text, GUIStyle style, GUIStyle shadow, float s)
        {
            if (string.IsNullOrEmpty(text)) return;
            GUI.Label(new Rect(r.x + 1.3f * s, r.y + 1.6f * s, r.width, r.height), text, shadow);
            GUI.Label(r, text, style);
        }

        private static string FormatMb(long bytes)
        {
            double mb = bytes / 1048576.0;
            return mb.ToString("0.00", CultureInfo.InvariantCulture) + " MB";
        }

        private void SetNotice(string text, int kind)
        {
            noticeText = text;
            noticeKind = kind;
        }

        private ModelEntry FindEntry(string id)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].Id, id, StringComparison.OrdinalIgnoreCase)) return entries[i];
            }
            return null;
        }

        private void ReloadStatusIfNeeded(bool force)
        {
            float now = Time.unscaledTime;
            if (!force && now < nextStatusReload) return;
            nextStatusReload = now + 0.4f;
            string path = ExtensionModelInstaller.ModelStatusFile;
            if (string.IsNullOrEmpty(path)) { statusError = null; return; }
            try
            {
                if (!File.Exists(path)) { statusError = null; return; }
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                List<ModelEntry> parsed = new List<ModelEntry>();
                bool headerSeen = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line == null) continue;
                    line = line.TrimEnd('\r');
                    if (!headerSeen)
                    {
                        if (line.StartsWith("model\tid\t", StringComparison.Ordinal)) headerSeen = true;
                        continue;
                    }
                    if (!line.StartsWith("model\t", StringComparison.Ordinal)) continue;
                    string[] p = line.Split('\t');
                    if (p.Length < 9) continue;
                    if (p[7] == "1" || p[8] != "1") continue; // only enabled, optional models (Kipfel is synced at startup)
                    long size;
                    if (!long.TryParse(p[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out size)) size = 0;
                    ModelEntry e = new ModelEntry();
                    e.Id = p[1]; e.Title = p[2]; e.Author = p[3]; e.SizeBytes = size;
                    e.Installed = (p[5] == "1"); e.Pending = (p[6] == "1"); e.Required = false;
                    parsed.Add(e);
                }
                if (headerSeen)
                {
                    entries.Clear();
                    entries.AddRange(parsed);
                    hasStatusSnapshot = true;
                    statusError = null;
                }
                else
                {
                    statusError = "清单格式无效";
                    nextStatusReload = Time.unscaledTime + 0.25f;
                }
            }
            catch (Exception ex)
            {
                statusError = ex.Message;
                nextStatusReload = Time.unscaledTime + 0.25f;
            }
        }

        // Watches only the lightweight in-memory job states of visible optional models.
        private void TickJobs()
        {
            if (!hasStatusSnapshot || entries.Count == 0) return;
            List<string> ids = new List<string>(entries.Count);
            for (int i = 0; i < entries.Count; i++) ids.Add(entries[i].Id);
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                string st = ExtensionModelInstaller.GetModelJobState(id);
                if (st == null) st = "";
                string prev;
                if (!lastJobStates.TryGetValue(id, out prev)) { lastJobStates[id] = st; continue; }
                if (prev == st) continue;
                lastJobStates[id] = st;
                if (st == "ok" || st == "failed")
                {
                    ReloadStatusIfNeeded(true);
                    if (st == "ok")
                    {
                        ModelEntry now = FindEntry(id);
                        if (now != null && now.Pending) SetNotice("已下载完成 · 重启游戏后生效", 2);
                        else if (now != null && now.Installed) SetNotice("已是最新版本 · 无需更新", 2);
                        else SetNotice("下载完成 · 重启游戏后生效", 2);
                    }
                    else SetNotice("下载失败 · 点击「重试」再次尝试", 3);
                }
            }
        }

        // label, normal/hover palette, clickable, text tint for the button label.
        private static void GetButtonState(ModelEntry e, out string label, out int normalPalette, out bool clickable)
        {
            string js = ExtensionModelInstaller.GetModelJobState(e.Id);
            if (js == null) js = "";
            if (js == "queued") { label = "排队中"; normalPalette = 6; clickable = false; return; }
            if (js == "downloading") { label = "下载中…"; normalPalette = 6; clickable = false; return; }
            if (e.Pending) { label = "待生效"; normalPalette = 7; clickable = false; return; }
            if (js == "failed") { label = "重试"; normalPalette = 4; clickable = true; return; }
            if (js == "ok" && !e.Installed) { label = "待生效"; normalPalette = 7; clickable = false; return; }
            if (e.Installed) { label = "更新"; normalPalette = 2; clickable = true; return; }
            label = "下载"; normalPalette = 0; clickable = true;
        }

        private static int HoverPalette(int normalPalette)
        {
            if (normalPalette == 0) return 1;
            if (normalPalette == 2) return 3;
            if (normalPalette == 4) return 5;
            return normalPalette;
        }

        private static Color ButtonTextColor(int normalPalette)
        {
            if (normalPalette == 4) return new Color(1f, 0.94f, 0.82f, 1f);
            if (normalPalette == 6) return new Color(0.76f, 0.74f, 0.88f, 1f);
            if (normalPalette == 7) return new Color(0.84f, 1f, 0.96f, 1f);
            return new Color(0.97f, 0.95f, 1f, 1f);
        }

        private void OnGUI()
        {
            Event evt = Event.current;
            if (evt == null) return;
            bool repaint = evt.type == EventType.Repaint;
            bool leftDown = evt.type == EventType.MouseDown && evt.button == 0;
            if (!repaint && !leftDown) return;
            int stage;
            try { stage = PlayerGuideHint.DetectStage(); }
            catch { return; }
            if (stage <= 0) return; // gameplay, pause menu, model list page, transitions: completely inert
            if (Screen.width < 640 || Screen.height < 360) return;
            float baseS = Mathf.Clamp(Screen.height / 1080f, 0.72f, 2.5f);
            float s = baseS * CardScale;

            if (collapsed)
            {
                int cw = Mathf.RoundToInt(200f * s), ch = Mathf.RoundToInt(36f * s);
                float cx = Screen.width - cw - Mathf.RoundToInt(34f * s);
                float cy = Mathf.RoundToInt(24f * s);
                if (cx < 8f) cx = 8f;
                if (cy < 8f) cy = 8f;
                Rect cr = new Rect(cx, cy, cw, ch);
                if (repaint)
                {
                    EnsureStyles(s);
                    bool hover = cr.Contains(evt.mousePosition);
                    DrawPill(cr, hover ? 1 : 0, Mathf.Max(0.8f, 1.1f * s), ch * 0.5f);
                    buttonStyle.normal.textColor = ButtonTextColor(0);
                    DrawCentered(cr, "模型下载 · 展开", s);
                }
                else if (cr.Contains(evt.mousePosition))
                {
                    collapsed = false;
                    nextStatusReload = 0f;
                    evt.Use();
                }
                return;
            }

            float x = Screen.width - Mathf.RoundToInt(CardWidth * s) - Mathf.RoundToInt(34f * s);
            float y = Mathf.RoundToInt(24f * s);
            if (x < 8f) x = 8f;
            if (y < 8f) y = 8f;
            int w = Mathf.RoundToInt(CardWidth * s);
            int h = Mathf.RoundToInt(CardHeight * s);
            float px = 34f * s;
            float contentW = w - 68f * s;
            float rowH = RowHeight * s;
            float gap = RowGap * s;
            float rowsStartY = y + RowStartY * s;

            if (repaint)
            {
                EnsureStyles(s);
                TickJobs();
                ReloadStatusIfNeeded(false);
                int totalPages = Mathf.Max(1, (entries.Count + PageSize - 1) / PageSize);
                if (page >= totalPages) page = totalPages - 1;
                if (page < 0) page = 0;

                DrawPill(new Rect(x, y, w, h), 12, Mathf.Max(0.8f, 1.25f * s), 18f * s);
                float accentW = Mathf.Max(2f, 4.5f * s);
                DrawPill(new Rect(x + 8f * s, y + 14f * s, accentW, h - 28f * s), 11, 0.65f, accentW * 0.5f);

                DrawText(new Rect(x + px, y + 18f * s, w - px - 170f * s, 40f * s), "模型下载（按需）", titleStyle, titleShadowStyle, s);
                Rect collapseRect = new Rect(x + w - 20f * s - 124f * s, y + 20f * s, 124f * s, 32f * s);
                bool collapseHover = collapseRect.Contains(evt.mousePosition);
                DrawPill(collapseRect, collapseHover ? 9 : 8, Mathf.Max(0.8f, 1.1f * s), collapseRect.height * 0.5f);
                buttonStyle.normal.textColor = new Color(0.90f, 0.88f, 0.98f, 1f);
                DrawCentered(collapseRect, "收起", s);

                DrawText(new Rect(x + px, y + 60f * s, contentW, 28f * s), "启动只自动更新 Kipfel；其他模型点「下载」才会下载，不点不下载。", subtitleStyle, subtitleShadowStyle, s);
                DrawText(new Rect(x + px, y + 86f * s, contentW, 28f * s), "后台下载完成后，重启游戏即可生效；已下载的模型不会自动删除。", subtitleStyle, subtitleShadowStyle, s);

                string ntext = noticeText;
                int nkind = noticeKind;
                if (string.IsNullOrEmpty(ntext))
                {
                    if (entries.Count == 0)
                    {
                        if (statusError != null) { ntext = "读取模型清单失败 · 稍后会自动重试"; nkind = 3; }
                        else { ntext = "正在读取模型清单…"; nkind = 1; }
                    }
                    else { ntext = "想要哪个就下载哪个；未点击的模型不会下载。"; nkind = 0; }
                }
                if (nkind == 1) noticeStyle.normal.textColor = new Color(0.82f, 0.88f, 1f, 1f);
                else if (nkind == 2) noticeStyle.normal.textColor = new Color(0.62f, 0.98f, 0.86f, 1f);
                else if (nkind == 3) noticeStyle.normal.textColor = new Color(1f, 0.73f, 0.42f, 1f);
                else noticeStyle.normal.textColor = new Color(0.96f, 0.90f, 0.74f, 1f);
                DrawText(new Rect(x + px, y + 124f * s, contentW, 30f * s), ntext, noticeStyle, noticeShadowStyle, s);

                float rowW = contentW;
                int installedCount = 0, pendingCount = 0;
                for (int k = 0; k < entries.Count; k++) { if (entries[k].Installed) installedCount++; if (entries[k].Pending) pendingCount++; }
                int start = page * PageSize;
                int visible = Mathf.Min(PageSize, entries.Count - start);
                if (visible <= 0)
                {
                    Rect er = new Rect(x + px, rowsStartY, rowW, PageSize * (rowH + gap) - gap);
                    DrawText(er, entries.Count == 0 ? "（等待模型清单）" : "（暂无更多模型）", emptyStyle, emptyShadowStyle, s);
                }
                for (int i = 0; i < visible; i++)
                {
                    ModelEntry e = entries[start + i];
                    float ry = rowsStartY + i * (rowH + gap);
                    Rect rowRect = new Rect(x + px, ry, rowW, rowH);
                    DrawPill(rowRect, 10, Mathf.Max(0.75f, 0.8f * s), Mathf.Max(4f, 10f * s));
                    float btnW = 146f * s;
                    float textW = rowW - 18f * s - 14f * s - btnW - 10f * s;
                    DrawText(new Rect(x + px + 18f * s, ry + 6f * s, textW, 32f * s), e.Title, rowTitleStyle, rowTitleShadowStyle, s);
                    string meta = FormatMb(e.SizeBytes) + "  ·  " + (string.IsNullOrEmpty(e.Author) ? "作者未署名" : e.Author);
                    DrawText(new Rect(x + px + 18f * s, ry + 34f * s, textW, 24f * s), meta, rowMetaStyle, rowMetaShadowStyle, s);
                    Rect btnRect = new Rect(x + px + rowW - 12f * s - btnW, ry + 17f * s, btnW, 32f * s);
                    string label; int normalPalette; bool clickable;
                    GetButtonState(e, out label, out normalPalette, out clickable);
                    bool hover = clickable && btnRect.Contains(evt.mousePosition);
                    DrawPill(btnRect, hover ? HoverPalette(normalPalette) : normalPalette, Mathf.Max(0.8f, 1.1f * s), btnRect.height * 0.5f);
                    buttonStyle.normal.textColor = ButtonTextColor(normalPalette);
                    DrawCentered(btnRect, label, s);
                }

                DrawText(new Rect(x + px, y + FooterY * s, 480f * s, 36f * s), "第 " + (page + 1).ToString() + " / " + totalPages.ToString() + " 页  ·  已安装 " + installedCount.ToString() + " / " + entries.Count.ToString() + (pendingCount > 0 ? "  ·  待生效 " + pendingCount.ToString() : ""), footerStyle, footerShadowStyle, s);
                bool prevEnabled = page > 0;
                bool nextEnabled = page < totalPages - 1;
                float pagerH = 32f * s;
                float pagerW = 112f * s;
                float nextX = x + px + rowW - pagerW;
                float prevX = nextX - pagerW - 10f * s;
                Rect prevRect = new Rect(prevX, y + FooterY * s, pagerW, pagerH);
                Rect nextRect = new Rect(nextX, y + FooterY * s, pagerW, pagerH);
                bool ph = prevEnabled && prevRect.Contains(evt.mousePosition);
                DrawPill(prevRect, !prevEnabled ? 6 : (ph ? 9 : 8), Mathf.Max(0.8f, 1.1f * s), pagerH * 0.5f);
                buttonStyle.normal.textColor = prevEnabled ? new Color(0.92f, 0.90f, 1f, 1f) : new Color(0.60f, 0.58f, 0.72f, 1f);
                DrawCentered(prevRect, "上一页", s);
                bool nh = nextEnabled && nextRect.Contains(evt.mousePosition);
                DrawPill(nextRect, !nextEnabled ? 6 : (nh ? 9 : 8), Mathf.Max(0.8f, 1.1f * s), pagerH * 0.5f);
                buttonStyle.normal.textColor = nextEnabled ? new Color(0.92f, 0.90f, 1f, 1f) : new Color(0.60f, 0.58f, 0.72f, 1f);
                DrawCentered(nextRect, "下一页", s);

                if (!loggedFirstShow)
                {
                    loggedFirstShow = true;
                    Debug.Log("[HFFMomo.Extension] On-demand model card shown (stage=" + stage + ", optionalModels=" + entries.Count.ToString() + ").");
                }
                return;
            }

            // MouseDown (left) outside Repaint
            if (!leftDown) return;
            ReloadStatusIfNeeded(false);
            Rect collapseHit = new Rect(x + w - 20f * s - 124f * s, y + 20f * s, 124f * s, 32f * s);
            if (collapseHit.Contains(evt.mousePosition))
            {
                collapsed = true;
                evt.Use();
                return;
            }
            int pages = Mathf.Max(1, (entries.Count + PageSize - 1) / PageSize);
            if (page >= pages) page = pages - 1;
            if (page < 0) page = 0;
            int startIndex = page * PageSize;
            int shown = Mathf.Min(PageSize, entries.Count - startIndex);
            for (int i = 0; i < shown; i++)
            {
                ModelEntry e = entries[startIndex + i];
                float ry = rowsStartY + i * (rowH + gap);
                Rect btnRect = new Rect(x + px + contentW - 12f * s - 146f * s, ry + 17f * s, 146f * s, 32f * s);
                if (!btnRect.Contains(evt.mousePosition)) continue;
                string label; int normalPalette; bool clickable;
                GetButtonState(e, out label, out normalPalette, out clickable);
                if (!clickable) { evt.Use(); return; }
                if (ExtensionModelInstaller.RequestModelDownload(e.Id))
                {
                    lastJobStates[e.Id] = "queued";
                    if (e.Installed) SetNotice("正在检查更新 · 完成后会提示", 1);
                    else SetNotice("已加入下载队列 · 完成后重启游戏生效", 1);
                }
                else SetNotice("暂时无法开始下载 · 请稍后重试", 3);
                evt.Use();
                return;
            }
            float mPagerW = 112f * s, mPagerH = 32f * s;
            float mNextX = x + px + contentW - mPagerW;
            float mPrevX = mNextX - mPagerW - 10f * s;
            Rect mPrevRect = new Rect(mPrevX, y + FooterY * s, mPagerW, mPagerH);
            Rect mNextRect = new Rect(mNextX, y + FooterY * s, mPagerW, mPagerH);
            if (page > 0 && mPrevRect.Contains(evt.mousePosition)) { page--; evt.Use(); return; }
            if (page < pages - 1 && mNextRect.Contains(evt.mousePosition)) { page++; evt.Use(); return; }
            if (new Rect(x, y, w, h).Contains(evt.mousePosition)) evt.Use();
        }

        private void DrawCentered(Rect r, string text, float s)
        {
            GUI.Label(new Rect(r.x + 1.2f * s, r.y + 1.5f * s, r.width, r.height), text, buttonShadowStyle);
            GUI.Label(r, text, buttonStyle);
        }

        private void OnDestroy()
        {
            DestroyPillCache();
            if (uiFont != null) { UnityEngine.Object.Destroy(uiFont); uiFont = null; }
            titleStyle = null; titleShadowStyle = null; subtitleStyle = null; subtitleShadowStyle = null;
            noticeStyle = null; noticeShadowStyle = null; rowTitleStyle = null; rowTitleShadowStyle = null;
            rowMetaStyle = null; rowMetaShadowStyle = null; buttonStyle = null; buttonShadowStyle = null;
            footerStyle = null; footerShadowStyle = null; emptyStyle = null; emptyShadowStyle = null;
            styleKey = -1;
        }
    }
}
