using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace HFFMomo.Updater
{
    internal static class Program
    {
        private static string logPath;
        private static readonly object logLock = new object();

        public static void Log(string message)
        {
            try
            {
                lock (logLock)
                {
                    if (logPath == null) return;
                    File.AppendAllText(logPath, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "] " + message + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch { }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; ServicePointManager.DefaultConnectionLimit = 16; } catch { }
            Dictionary<string, string> opts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("--", StringComparison.Ordinal)) continue;
                string key = a.Substring(2);
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) opts[key] = args[++i];
                else opts[key] = "1";
            }
            string gameDir = null; opts.TryGetValue("game", out gameDir);
            if (string.IsNullOrEmpty(gameDir)) return 1;
            gameDir = Path.GetFullPath(gameDir);
            string bootstrapVersion = "2.0.0"; opts.TryGetValue("bootstrap-version", out bootstrapVersion);
            string baseOverride = null; opts.TryGetValue("base", out baseOverride);
            bool headless = opts.ContainsKey("headless");
            logPath = Path.Combine(Path.Combine(gameDir, "HFFMomo"), Path.Combine("Runtime", "bootstrap.log"));
            try { Directory.CreateDirectory(Path.GetDirectoryName(logPath)); } catch { }
            Log("updater start version=2.0.1 bootstrap=" + bootstrapVersion + " game=" + gameDir + " headless=" + headless + (baseOverride != null ? " base=" + baseOverride : ""));
            UpdateStatus status = new UpdateStatus();
            int exitCode = 1;
            Thread worker = new Thread(delegate()
            {
                try { exitCode = Engine.Run(gameDir, bootstrapVersion, baseOverride, status); }
                catch (Exception ex) { Log("FATAL: " + ex.ToString()); status.Update("HFFMomo 更新失败", "更新器异常：" + ex.Message, 100); status.Finish(5000); exitCode = 1; }
                finally { status.EnsureFinished(); Log("updater exit code=" + exitCode); }
            });
            worker.IsBackground = true; worker.Name = "HFFMomoUpdaterWorker"; worker.Start();
            if (headless) { worker.Join(); return exitCode; }
            UpdateForm form = new UpdateForm(status);
            ApplicationContext appCtx = new ApplicationContext();
            System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); timer.Interval = 60;
            timer.Tick += delegate { bool finished = form.Poll(); if (finished) { timer.Stop(); if (form.Visible) form.Close(); appCtx.ExitThread(); } };
            timer.Start();
            try { Application.Run(appCtx); }
            finally { timer.Stop(); timer.Dispose(); form.Dispose(); }
            worker.Join(5000);
            return exitCode;
        }
    }

    internal sealed class UpdateStatus
    {
        private readonly object sync = new object();
        private bool show, done; private string title = "正在检查 HFFMomo 更新…", detail = ""; private int percent; private DateTime holdUntil = DateTime.MaxValue;
        public void Update(string title, string detail, int percent) { lock (sync) { this.title = title; this.detail = detail; this.percent = Math.Max(0, Math.Min(100, percent)); } }
        public void Show(string title, string detail) { lock (sync) { this.title = title; this.detail = detail; this.percent = 0; this.show = true; } }
        public void Finish(int holdMs) { lock (sync) { if (!done) { done = true; holdUntil = DateTime.UtcNow.AddMilliseconds(Math.Max(0, holdMs)); } } }
        public void EnsureFinished() { lock (sync) { if (!done) { done = true; holdUntil = DateTime.UtcNow; } } }
        public void Snapshot(out bool show, out bool done, out DateTime holdUntil, out string title, out string detail, out int percent)
        {
            lock (sync) { show = this.show; done = this.done; holdUntil = this.holdUntil; title = this.title; detail = this.detail; percent = this.percent; }
        }
    }

    internal sealed class UpdateForm : Form
    {
        private readonly UpdateStatus status;
        private readonly Label titleLabel, detailLabel, footLabel;
        private readonly ProgressBar progress;

        public UpdateForm(UpdateStatus status)
        {
            this.status = status;
            Text = "HFFMomo 更新器";
            ClientSize = new Size(544, 174);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ControlBox = false;
            ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(250, 250, 252);
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            titleLabel = new Label(); titleLabel.Bounds = new Rectangle(24, 18, 496, 30); titleLabel.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold); titleLabel.ForeColor = Color.FromArgb(38, 34, 66); titleLabel.Text = "正在检查 HFFMomo 更新…";
            detailLabel = new Label(); detailLabel.Bounds = new Rectangle(24, 54, 496, 42); detailLabel.ForeColor = Color.FromArgb(70, 70, 84); detailLabel.Text = "";
            progress = new ProgressBar(); progress.Bounds = new Rectangle(24, 104, 496, 22); progress.Minimum = 0; progress.Maximum = 100; progress.Style = ProgressBarStyle.Continuous;
            footLabel = new Label(); footLabel.Bounds = new Rectangle(24, 136, 496, 24); footLabel.ForeColor = Color.FromArgb(120, 120, 132); footLabel.Text = "更新完成后会自动进入游戏，无需退出重进。";
            Controls.Add(titleLabel); Controls.Add(detailLabel); Controls.Add(progress); Controls.Add(footLabel);
        }

        public bool Poll()
        {
            bool show, done; DateTime hold; string title, detail; int percent;
            status.Snapshot(out show, out done, out hold, out title, out detail, out percent);
            int value = Math.Max(0, Math.Min(100, percent));
            if (show && !Visible) { if (!done || DateTime.UtcNow < hold) { titleLabel.Text = title; detailLabel.Text = detail; progress.Value = value; Show(); BringToFront(); Activate(); } }
            else if (Visible) { titleLabel.Text = title; detailLabel.Text = detail; progress.Value = value; }
            if (!done) return false;
            if (!show) return true;
            return DateTime.UtcNow >= hold && (!Visible || DateTime.UtcNow >= hold);
        }
    }

    internal sealed class ManifestInfo
    {
        public int Schema, MinHost; public string Version, MinBootstrap, EntryAssembly, EntryType, PackagePath, PackageSha256, Source, NormalizedJson; public long PackageSize;

        public static ManifestInfo Parse(string text, string sourceBase)
        {
            if (text == null) throw new InvalidDataException("empty manifest");
            ManifestInfo m = new ManifestInfo();
            m.Schema = (int)JsonLite.GetLong(text, "schema", -1);
            if (m.Schema != 1) throw new InvalidDataException("unsupported manifest schema " + m.Schema);
            string id = JsonLite.GetString(text, "id");
            if (!string.Equals(id, "hffmomo-runtime", StringComparison.Ordinal)) throw new InvalidDataException("manifest id is not hffmomo-runtime: " + id);
            m.Version = JsonLite.GetString(text, "version");
            if (string.IsNullOrEmpty(m.Version) || !Regex.IsMatch(m.Version, "^[0-9]+(\\.[0-9]+){1,3}$")) throw new InvalidDataException("invalid runtime version: " + m.Version);
            m.MinHost = (int)JsonLite.GetLong(text, "minHost", 1); if (m.MinHost < 1) m.MinHost = 1;
            m.MinBootstrap = JsonLite.GetString(text, "minBootstrapVersion"); if (string.IsNullOrEmpty(m.MinBootstrap)) m.MinBootstrap = "0.0.0";
            if (!Regex.IsMatch(m.MinBootstrap, "^[0-9]+(\\.[0-9]+){1,3}$")) throw new InvalidDataException("invalid minBootstrapVersion: " + m.MinBootstrap);
            m.EntryAssembly = JsonLite.GetString(text, "entryAssembly");
            if (string.IsNullOrEmpty(m.EntryAssembly) || !Regex.IsMatch(m.EntryAssembly, "^[A-Za-z0-9_.-]+$")) throw new InvalidDataException("invalid entryAssembly: " + m.EntryAssembly);
            m.EntryType = JsonLite.GetString(text, "entryType");
            if (string.IsNullOrEmpty(m.EntryType) || m.EntryType.IndexOf('.') < 0) throw new InvalidDataException("invalid entryType: " + m.EntryType);
            m.PackagePath = (JsonLite.GetString(text, "packagePath") ?? "").Replace('\\', '/');
            if (m.PackagePath.Length == 0 || m.PackagePath.StartsWith("/", StringComparison.Ordinal) || m.PackagePath.IndexOf(':') >= 0) throw new InvalidDataException("invalid packagePath: " + m.PackagePath);
            foreach (string seg in m.PackagePath.Split('/')) if (seg.Length == 0 || seg == "." || seg == "..") throw new InvalidDataException("unsafe packagePath: " + m.PackagePath);
            m.PackageSize = JsonLite.GetLong(text, "packageSize", -1);
            if (m.PackageSize <= 0 || m.PackageSize > 64L * 1024 * 1024) throw new InvalidDataException("invalid packageSize: " + m.PackageSize);
            m.PackageSha256 = (JsonLite.GetString(text, "packageSha256") ?? "").ToLowerInvariant();
            if (!Regex.IsMatch(m.PackageSha256, "^[0-9a-f]{64}$")) throw new InvalidDataException("invalid packageSha256");
            m.Source = sourceBase;
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"schema\": 1,\n");
            sb.Append("  \"id\": \"hffmomo-runtime\",\n");
            sb.Append("  \"version\": \"" + JsonLite.Escape(m.Version) + "\",\n");
            sb.Append("  \"minHost\": " + m.MinHost + ",\n");
            sb.Append("  \"minBootstrapVersion\": \"" + JsonLite.Escape(m.MinBootstrap) + "\",\n");
            sb.Append("  \"entryAssembly\": \"" + JsonLite.Escape(m.EntryAssembly) + "\",\n");
            sb.Append("  \"entryType\": \"" + JsonLite.Escape(m.EntryType) + "\",\n");
            sb.Append("  \"packagePath\": \"" + JsonLite.Escape(m.PackagePath) + "\",\n");
            sb.Append("  \"packageSize\": " + m.PackageSize + ",\n");
            sb.Append("  \"packageSha256\": \"" + m.PackageSha256 + "\"\n");
            sb.Append("}\n");
            m.NormalizedJson = sb.ToString();
            return m;
        }
    }

    internal static class JsonLite
    {
        public static string GetString(string text, string key)
        {
            Match m = Regex.Match(text ?? "", "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!m.Success) return null;
            return Unescape(m.Groups[1].Value);
        }
        public static long GetLong(string text, string key, long defaultValue)
        {
            Match m = Regex.Match(text ?? "", "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?[0-9]+)");
            long v; if (m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return defaultValue;
        }
        private static string Unescape(string s)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char e = s[++i];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break; case 'r': sb.Append('\r'); break; case 't': sb.Append('\t'); break;
                    case '"': sb.Append('"'); break; case '\\': sb.Append('\\'); break; case '/': sb.Append('/'); break;
                    case 'u': if (i + 4 < s.Length) { int code; if (int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) { sb.Append((char)code); i += 4; } else sb.Append('u'); } else sb.Append('u'); break;
                    default: sb.Append(e); break;
                }
            }
            return sb.ToString();
        }
        public static string Escape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) { if (c == '\\' || c == '"') sb.Append('\\').Append(c); else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r"); else if (c == '\t') sb.Append("\\t"); else sb.Append(c); }
            return sb.ToString();
        }
    }

    internal sealed class LocalState
    {
        public string ActiveVersion, PackageSha256, Dir;
    }

    internal sealed class FetchResult
    {
        private readonly object sync = new object(); private ManifestInfo info; private string error;
        public void SetInfo(ManifestInfo value) { lock (sync) { info = value; } }
        public void SetError(string value) { lock (sync) { error = value; } }
        public ManifestInfo Info { get { lock (sync) { return info; } } }
        public string Error { get { lock (sync) { return error; } } }
    }

    internal static class Engine
    {
        private const long MaxRuntimeZipBytes = 64L * 1024 * 1024;
        private static readonly string[] DefaultBases = new string[]
        {
            "https://gitee.com/hffmomo/HFF-momo-Replace-the-official-default-model/raw/main/",
            "https://raw.githubusercontent.com/HFFmomo/HFF-momo-Replace-the-official-default-model/main/",
            "https://fastly.jsdelivr.net/gh/HFFmomo/HFF-momo-Replace-the-official-default-model@main/",
            "https://cdn.jsdelivr.net/gh/HFFmomo/HFF-momo-Replace-the-official-default-model@main/"
        };

        public static int Run(string gameDir, string bootstrapVersion, string baseOverride, UpdateStatus status)
        {
            string root = Path.Combine(Path.Combine(gameDir, "HFFMomo"), "Runtime");
            string versions = Path.Combine(root, "versions"); string statePath = Path.Combine(root, "state.json"); string downloads = Path.Combine(root, "downloads");
            Directory.CreateDirectory(root); Directory.CreateDirectory(versions); Directory.CreateDirectory(downloads);
            // Do not race a second game instance on the shared temporary ZIP and state.
            using (FileStream updateLock = new FileStream(Path.Combine(root, "update.lock"),
                FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
            {
                return Install(root, versions, statePath, downloads, bootstrapVersion, baseOverride, status);
            }
        }

        private static int Install(string root, string versions, string statePath, string downloads,
            string bootstrapVersion, string baseOverride, UpdateStatus status)
        {
            LocalState local = ReadState(statePath, root);
            if (local != null) Program.Log("local runtime: version=" + local.ActiveVersion + " sha=" + local.PackageSha256 + " dir=" + local.Dir);
            else Program.Log("local runtime: none");
            string[] bases = DefaultBases;
            if (!string.IsNullOrEmpty(baseOverride)) bases = new string[] { baseOverride.EndsWith("/") ? baseOverride : baseOverride + "/" };
            status.Update("正在检查 HFFMomo 更新…", "正在连接仓库镜像（优先 Gitee）…", 0);
            List<FetchResult> fetched = FetchManifests(bases, 3500);
            ManifestInfo best = null;
            foreach (FetchResult r in fetched)
            {
                ManifestInfo m = r.Info;
                if (m == null) { Program.Log("manifest failed: " + r.Error); continue; }
                Program.Log("manifest from " + m.Source + " version=" + m.Version + " size=" + m.PackageSize + " sha=" + m.PackageSha256);
                if (m.MinHost > 1) { Program.Log("skip " + m.Source + ": minHost=" + m.MinHost + " > 1"); continue; }
                if (CompareSemver(bootstrapVersion, m.MinBootstrap) < 0) { Program.Log("skip " + m.Source + ": requires bootstrap " + m.MinBootstrap + ", current " + bootstrapVersion); continue; }
                if (best == null || CompareSemver(m.Version, best.Version) > 0) best = m;
            }
            if (best == null)
            {
                if (local != null) { Program.Log("no usable remote manifest; fallback local " + local.ActiveVersion); status.Update("HFFMomo 使用本机运行时 v" + local.ActiveVersion, "仓库暂时不可达，仍可正常进入游戏。", 100); status.Finish(700); return 0; }
                Program.Log("no usable remote manifest and no local runtime"); status.Show("HFFMomo 更新失败", "无法连接下载源（Gitee / GitHub / jsDelivr），且本机没有已安装的运行时。请检查网络后重新启动游戏。"); status.Finish(6000); return 1;
            }
            Program.Log("remote best: version=" + best.Version + " source=" + best.Source + (local != null ? " local=" + local.ActiveVersion : " local=none"));
            if (local != null && CompareSemver(best.Version, local.ActiveVersion) <= 0)
            {
                Program.Log("runtime up to date (" + local.ActiveVersion + " >= " + best.Version + ")");
                status.Update("HFFMomo 运行时已是最新 v" + local.ActiveVersion, "正在继续启动…", 100); status.Finish(0); return 0;
            }
            Program.Log("update needed: " + (local == null ? "none" : local.ActiveVersion) + " -> " + best.Version);
            status.Show("正在更新 HFFMomo 到 v" + best.Version, "准备下载运行时（约 " + FormatMB(best.PackageSize) + "）…");
            string zipTmp = Path.Combine(downloads, "runtime-" + SafeVersion(best.Version) + ".zip.tmp");
            bool downloaded = false; string lastError = "";
            foreach (string rawBase in bases)
            {
                string baseUrl = rawBase.EndsWith("/") ? rawBase : rawBase + "/";
                try
                {
                    if (File.Exists(zipTmp)) File.Delete(zipTmp);
                    string pkgUrl = baseUrl + best.PackagePath;
                    Program.Log("downloading package from " + baseUrl);
                    DownloadFile(pkgUrl, zipTmp, best.PackageSize, best.Version, status);
                    VerifyFile(zipTmp, best.PackageSize, best.PackageSha256);
                    Program.Log("package verified from " + baseUrl + " sha=" + best.PackageSha256); downloaded = true; break;
                }
                catch (Exception ex)
                {
                    lastError = ex.Message; Program.Log("download/verify failed from " + baseUrl + ": " + lastError);
                    try { if (File.Exists(zipTmp)) File.Delete(zipTmp); } catch { }
                }
            }
            if (!downloaded)
            {
                if (local != null) { Program.Log("all mirrors failed; using local " + local.ActiveVersion); status.Update("更新暂未完成，使用本机版本 v" + local.ActiveVersion, "下载失败，已回退本地缓存。", 100); status.Finish(4000); return 0; }
                Program.Log("no local runtime to fall back to; download failed: " + lastError); status.Update("HFFMomo 更新失败", "下载失败：" + lastError, 100); status.Finish(6000); return 1;
            }
            string dirName = SafeVersion(best.Version) + "_" + best.PackageSha256.Substring(0, 8);
            string target = Path.Combine(versions, dirName); string staging = Path.Combine(versions, dirName + ".staging");
            try
            {
                status.Update("正在安装 HFFMomo v" + best.Version, "解压并校验运行时文件…", 94);
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                ZipExtractor.ExtractZipSafely(zipTmp, staging);
                string entryPath = Path.GetFullPath(Path.Combine(staging, best.EntryAssembly));
                string stagingFull = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
                if (!entryPath.StartsWith(stagingFull, StringComparison.OrdinalIgnoreCase) || !File.Exists(entryPath)) throw new InvalidDataException("runtime package is missing entry assembly " + best.EntryAssembly);
                File.WriteAllText(Path.Combine(staging, "runtime.json"), best.NormalizedJson, new UTF8Encoding(false));
                if (Directory.Exists(target))
                {
                    // Version + package hash uniquely identify an immutable directory; replace only a non-active copy.
                    string fullTarget = Path.GetFullPath(target); string localFull = local == null ? null : Path.GetFullPath(Path.Combine(root, local.Dir));
                    if (localFull != null && string.Equals(fullTarget, localFull, StringComparison.OrdinalIgnoreCase)) { Directory.Delete(staging, true); }
                    else { Directory.Delete(target, true); Directory.Move(staging, target); }
                }
                else Directory.Move(staging, target);
                string relDir = "versions/" + dirName;
                WriteState(statePath, new LocalState { ActiveVersion = best.Version, PackageSha256 = best.PackageSha256, Dir = relDir });
                Program.Log("installed runtime version=" + best.Version + " sha=" + best.PackageSha256 + " dir=" + relDir);
                string previousName = local == null ? null : Path.GetFileName(local.Dir.TrimEnd('/', '\\'));
                PruneVersions(versions, dirName, previousName);
            }
            catch (Exception ex)
            {
                Program.Log("install failed: " + ex.ToString()); try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
                if (local != null) { status.Update("更新暂未完成，使用本机版本 v" + local.ActiveVersion, "安装失败，已回退本地缓存。", 100); status.Finish(4500); return 0; }
                status.Update("HFFMomo 更新失败", "安装失败：" + ex.Message, 100); status.Finish(6000); return 1;
            }
            finally { try { if (File.Exists(zipTmp)) File.Delete(zipTmp); } catch { } }
            status.Update("HFFMomo 已更新到 v" + best.Version, "正在进入游戏…", 100); status.Finish(950);
            return 0;
        }

        private static List<FetchResult> FetchManifests(string[] bases, int waitMs)
        {
            FetchResult[] results = new FetchResult[bases.Length]; Thread[] threads = new Thread[bases.Length];
            for (int i = 0; i < bases.Length; i++)
            {
                int idx = i; results[idx] = new FetchResult();
                Thread t = new Thread(delegate()
                {
                    try
                    {
                        string baseUrl = bases[idx]; string url = baseUrl + "extensions/hffmomo/runtime/manifest.json";
                        string text = HttpGetText(url, 3000); results[idx].SetInfo(ManifestInfo.Parse(text, baseUrl));
                    }
                    catch (Exception ex) { results[idx].SetError(ex.GetType().Name + ": " + ex.Message); }
                });
                t.IsBackground = true; t.Name = "HFFMomoManifest" + idx; threads[idx] = t; t.Start();
            }
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(waitMs);
            for (int i = 0; i < threads.Length; i++) { int remain = (int)Math.Max(0, (deadline - DateTime.UtcNow).TotalMilliseconds); threads[i].Join(remain); }
            List<FetchResult> list = new List<FetchResult>(); foreach (FetchResult r in results) { if (r.Info == null && string.IsNullOrEmpty(r.Error)) r.SetError("timeout"); list.Add(r); }
            return list;
        }

        private static string HttpGetText(string url, int timeoutMs)
        {
            string requestUrl = url + (url.IndexOf('?') >= 0 ? "&" : "?") + "hffmomo=" + DateTime.UtcNow.Ticks;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(requestUrl);
            req.Method = "GET"; req.Timeout = timeoutMs; req.ReadWriteTimeout = timeoutMs; req.AllowAutoRedirect = true; req.UserAgent = "HFFMomo-Updater/2.0";
            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                if (resp.StatusCode != HttpStatusCode.OK) throw new IOException("HTTP " + (int)resp.StatusCode);
                using (Stream s = resp.GetResponseStream())
                {
                    if (s == null) throw new IOException("empty response");
                    byte[] buf = new byte[8192]; MemoryStream ms = new MemoryStream(); int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) { if (ms.Length + n > 65536) throw new InvalidDataException("manifest too large"); ms.Write(buf, 0, n); }
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }
        }

        private static void DownloadFile(string url, string destPath, long expectedSize, string version, UpdateStatus status)
        {
            string requestUrl = url + (url.IndexOf('?') >= 0 ? "&" : "?") + "hffmomo=" + DateTime.UtcNow.Ticks;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(requestUrl);
            req.Method = "GET"; req.Timeout = 15000; req.ReadWriteTimeout = 30000; req.AllowAutoRedirect = true; req.UserAgent = "HFFMomo-Updater/2.0";
            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                if (resp.StatusCode != HttpStatusCode.OK) throw new IOException("HTTP " + (int)resp.StatusCode);
                long contentLength = resp.ContentLength;
                using (Stream s = resp.GetResponseStream()) using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                {
                    if (s == null) throw new IOException("empty response stream");
                    byte[] buf = new byte[65536]; long total = 0; Stopwatch sw = Stopwatch.StartNew(); long lastReport = -1000; long windowStartBytes = 0; double windowStartSec = 0;
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        total += n;
                        if (total > MaxRuntimeZipBytes || (expectedSize > 0 && total > expectedSize)) throw new InvalidDataException("runtime package is larger than declared size");
                        fs.Write(buf, 0, n);
                        long now = sw.ElapsedMilliseconds;
                        if (now - lastReport >= 100)
                        {
                            lastReport = now; double sec = now / 1000.0; double speedKb = sec > 0.05 ? (total - windowStartBytes) / (sec - windowStartSec) / 1024.0 : 0;
                            windowStartBytes = total; windowStartSec = sec;
                            int denom = expectedSize > 0 ? (int)Math.Min(int.MaxValue, expectedSize) : 1;
                            int pct = expectedSize > 0 ? (int)Math.Min(90, total * 90 / (long)denom) : 10;
                            status.Update("正在更新 HFFMomo 到 v" + version, "下载中 " + FormatMB(total) + (expectedSize > 0 ? " / " + FormatMB(expectedSize) : "") + "   " + speedKb.ToString("0", CultureInfo.InvariantCulture) + " KB/s", pct);
                        }
                    }
                    if (contentLength > 0 && total != contentLength) throw new IOException("connection closed early (" + total + "/" + contentLength + ")");
                    Program.Log("download complete bytes=" + total + " elapsedMs=" + sw.ElapsedMilliseconds + " from " + url);
                }
            }
        }

        private static void VerifyFile(string path, long expectedSize, string expectedSha)
        {
            FileInfo fi = new FileInfo(path); if (fi.Length != expectedSize) throw new InvalidDataException("package size mismatch: got " + fi.Length + ", expected " + expectedSize);
            string sha; using (FileStream fs = File.OpenRead(path)) using (SHA256 h = SHA256.Create()) { byte[] d = h.ComputeHash(fs); StringBuilder sb = new StringBuilder(64); foreach (byte b in d) sb.Append(b.ToString("x2")); sha = sb.ToString(); }
            if (!string.Equals(sha, expectedSha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("package sha256 mismatch: got " + sha + ", expected " + expectedSha);
        }

        private static LocalState ReadState(string path, string root)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string text = File.ReadAllText(path); LocalState s = new LocalState();
                s.ActiveVersion = JsonLite.GetString(text, "activeVersion"); s.PackageSha256 = JsonLite.GetString(text, "packageSha256"); s.Dir = JsonLite.GetString(text, "dir");
                if (string.IsNullOrEmpty(s.ActiveVersion) || string.IsNullOrEmpty(s.Dir)) return null;
                string rootFull = Path.GetFullPath(root) + Path.DirectorySeparatorChar; string dirFull = Path.GetFullPath(Path.Combine(root, s.Dir));
                if (!dirFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) { Program.Log("state dir escapes runtime root; ignored"); return null; }
                string entry = "HFFMomo.Runtime.dll"; string rp = Path.Combine(dirFull, "runtime.json");
                if (File.Exists(rp)) { string ea = JsonLite.GetString(File.ReadAllText(rp), "entryAssembly"); if (!string.IsNullOrEmpty(ea)) entry = ea; }
                if (!File.Exists(Path.Combine(dirFull, entry))) { Program.Log("local runtime entry missing: " + Path.Combine(dirFull, entry)); return null; }
                return s;
            }
            catch (Exception ex) { Program.Log("ReadState failed: " + ex.Message); return null; }
        }

        private static void WriteState(string path, LocalState s)
        {
            string json = "{\n  \"activeVersion\": \"" + JsonLite.Escape(s.ActiveVersion) + "\",\n  \"packageSha256\": \"" + JsonLite.Escape(s.PackageSha256) + "\",\n  \"dir\": \"" + JsonLite.Escape(s.Dir) + "\",\n  \"updatedUtc\": \"" + DateTime.UtcNow.ToString("o") + "\"\n}\n";
            string tmp = path + ".tmp"; File.WriteAllText(tmp, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        private static void PruneVersions(string versionsDir, string keep, string previous)
        {
            try
            {
                foreach (string d in Directory.GetDirectories(versionsDir))
                {
                    string name = Path.GetFileName(d);
                    if (string.Equals(name, keep, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.IsNullOrEmpty(previous) && string.Equals(name, previous, StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(d, true); Program.Log("pruned old runtime dir " + name); } catch (Exception ex) { Program.Log("prune failed " + name + ": " + ex.Message); }
                }
            }
            catch (Exception ex) { Program.Log("PruneVersions failed: " + ex.Message); }
        }

        private static int CompareSemver(string a, string b)
        {
            string[] pa = (a ?? "0").Split('.'), pb = (b ?? "0").Split('.'); int n = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < n; i++) { int x = i < pa.Length ? ParsePart(pa[i]) : 0; int y = i < pb.Length ? ParsePart(pb[i]) : 0; if (x != y) return x < y ? -1 : 1; }
            return 0;
        }
        private static int ParsePart(string s) { int v; return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0; }
        private static string SafeVersion(string v) { return Regex.Replace(v ?? "0", "[^0-9A-Za-z._-]", "_"); }
        private static string FormatMB(long bytes) { return (bytes / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) + " MB"; }
    }

}