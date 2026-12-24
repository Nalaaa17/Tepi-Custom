using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Tepi
{
    // High-resolution logos for notifications, banners, and agent cards.
    // Always prefers the real app icon from Windows/Shell/EXE on disk or running processes;
    // falls back only to a clean, restrained monochrome/brand monogram badge.
    static class AppLogos
    {
        const int SizePx = 96;
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        static readonly string[][] ProcHints =
        {
            new[] { "antigravity", "Antigravity" },
            new[] { "antigravity", "Antigravity IDE" },
            new[] { "claude", "claude" },
            new[] { "cursor", "Cursor" },
            new[] { "vscode", "Code" },
            new[] { "code", "Code" },
            new[] { "zen", "zen" },
            new[] { "whatsapp", "WhatsApp" },
            new[] { "whatsapp", "WhatsApp.Root" },
            new[] { "telegram", "Telegram" },
            new[] { "discord", "Discord" },
            new[] { "teams", "ms-teams" },
            new[] { "teams", "Teams" },
            new[] { "slack", "slack" },
            new[] { "spotify", "Spotify" },
            new[] { "chrome", "chrome" },
            new[] { "msedge", "msedge" },
            new[] { "edge", "msedge" },
            new[] { "firefox", "firefox" },
            new[] { "outlook", "OUTLOOK" },
            new[] { "thunderbird", "thunderbird" },
            new[] { "apple music", "AppleMusic" },
            new[] { "applemusic", "AppleMusic" },
        };

        static string[] KnownExePaths(string canon)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            switch (canon)
            {
                case "antigravity":
                    return new[]
                    {
                        Path.Combine(local, @"Programs\Antigravity\Antigravity.exe"),
                        Path.Combine(local, @"Programs\Antigravity IDE\Antigravity IDE.exe"),
                        Path.Combine(pf, @"Antigravity\Antigravity.exe"),
                    };
                case "cursor":
                    return new[]
                    {
                        Path.Combine(local, @"Programs\cursor\Cursor.exe"),
                        Path.Combine(local, @"Programs\Cursor\Cursor.exe"),
                        Path.Combine(pf, @"Cursor\Cursor.exe"),
                    };
                case "vscode":
                    return new[]
                    {
                        Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe"),
                        Path.Combine(pf, @"Microsoft VS Code\Code.exe"),
                    };
                case "zen":
                    return new[]
                    {
                        Path.Combine(pf, @"Zen Browser\zen.exe"),
                        Path.Combine(pf86, @"Zen Browser\zen.exe"),
                        Path.Combine(local, @"Programs\Zen Browser\zen.exe"),
                        Path.Combine(local, @"Zen Browser\zen.exe"),
                    };
                case "telegram":
                    return new[]
                    {
                        Path.Combine(appData, @"Telegram Desktop\Telegram.exe"),
                        Path.Combine(local, @"Telegram Desktop\Telegram.exe"),
                    };
                case "discord":
                    return new[]
                    {
                        Path.Combine(local, @"Discord\Update.exe"),
                    };
                case "slack":
                    return new[]
                    {
                        Path.Combine(local, @"slack\slack.exe"),
                        Path.Combine(pf, @"Slack\slack.exe"),
                    };
                case "spotify":
                    return new[]
                    {
                        Path.Combine(appData, @"Spotify\Spotify.exe"),
                    };
                case "chrome":
                    return new[]
                    {
                        Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                        Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                    };
                case "edge":
                    return new[]
                    {
                        Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                        Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"),
                    };
                case "firefox":
                    return new[]
                    {
                        Path.Combine(pf, @"Mozilla Firefox\firefox.exe"),
                        Path.Combine(pf86, @"Mozilla Firefox\firefox.exe"),
                    };
                default:
                    return new string[0];
            }
        }

        public static string CanonicalKey(string appId, string appName)
        {
            string low = ((appId ?? "") + " " + (appName ?? "")).ToLowerInvariant();
            if (low.Contains("antigravity")) return "antigravity";
            if (low.Contains("claude")) return "claude";
            if (low.Contains("codex")) return "codex";
            if (low.Contains("cursor")) return "cursor";
            if (low.Contains("copilot")) return "copilot";
            if (low.Contains("droid") || low.Contains("factory")) return "droid";
            if (low.Contains("gemini")) return "gemini";
            if (low.Contains("vscode") || low.Contains("visual studio code") || low.Contains("\\code.exe") || appName == "Code") return "vscode";
            if (low.Contains("whatsapp")) return "whatsapp";
            if (low.Contains("telegram")) return "telegram";
            if (low.Contains("discord")) return "discord";
            if (low.Contains("teams")) return "teams";
            if (low.Contains("slack")) return "slack";
            if (low.Contains("outlook") || low.Contains("gmail") || low.Contains("mail.google") || low.Contains("thunderbird") || low.Contains("windowscommunicationsapps") || low.Contains("email") || low.Contains("mail")) return "email";
            if (low.Contains("zen")) return "zen";
            if (low.Contains("youtube")) return "youtube";
            if (low.Contains("apple music") || low.Contains("applemusic")) return "applemusic";
            if (low.Contains("spotify")) return "spotify";
            if (low.Contains("firefox")) return "firefox";
            if (low.Contains("chrome")) return "chrome";
            if (low.Contains("msedge") || low.Contains("edge")) return "edge";
            return "";
        }

        public static Bitmap Get(string appId, string appName)
        {
            string canon = CanonicalKey(appId, appName);
            string cacheKey = canon.Length > 0 ? "c:" + canon : "raw:" + (appId ?? "") + "|" + (appName ?? "");
            lock (cache)
            {
                Bitmap hit;
                if (cache.TryGetValue(cacheKey, out hit)) return hit;
            }
            Bitmap bmp = TryRealIcon(appId, appName, canon);
            if (bmp == null && canon.Length > 0) bmp = RenderCleanBadge(canon);
            if (bmp != null)
            {
                lock (cache)
                {
                    if (cache.Count >= 96) cache.Clear();
                    cache[cacheKey] = bmp;
                }
            }
            return bmp;
        }

        public static Bitmap ForAgent(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            return Get(kind, kind);
        }

        static Bitmap TryRealIcon(string appId, string appName, string canon)
        {
            try
            {
                // 1. Direct exe path in appId
                string candidate = appId ?? "";
                int bang = candidate.IndexOf('!');
                if (bang > 0) candidate = candidate.Substring(0, bang);
                if (candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                {
                    var direct = IconFromFile(candidate);
                    if (direct != null) return direct;
                }

                // 2. Known install locations on disk (most reliable for Antigravity, Cursor, VS Code, Zen, etc.)
                if (canon.Length > 0)
                {
                    foreach (var p in KnownExePaths(canon))
                    {
                        if (!File.Exists(p)) continue;
                        var fromDisk = IconFromFile(p);
                        if (fromDisk != null) return fromDisk;
                    }
                    // Discord keeps its real exe in app-* subfolder
                    if (canon == "discord")
                    {
                        string dRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
                        if (Directory.Exists(dRoot))
                            foreach (var dir in Directory.GetDirectories(dRoot, "app-*"))
                            {
                                string exe = Path.Combine(dir, "Discord.exe");
                                if (File.Exists(exe))
                                {
                                    var d = IconFromFile(exe);
                                    if (d != null) return d;
                                }
                            }
                    }
                }

                // 3. Running process executable
                string low = ((appId ?? "") + " " + (appName ?? "") + " " + canon).ToLowerInvariant();
                foreach (var hint in ProcHints)
                {
                    if (!low.Contains(hint[0])) continue;
                    foreach (var proc in Process.GetProcessesByName(hint[1]))
                    {
                        try
                        {
                            string path = proc.MainModule != null ? proc.MainModule.FileName : null;
                            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                            {
                                var fromProc = IconFromFile(path);
                                if (fromProc != null) return fromProc;
                            }
                        }
                        catch (Exception) { }
                        finally { proc.Dispose(); }
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        static Bitmap IconFromFile(string path)
        {
            // Prefer high-resolution Shell thumbnail/icon (96x96) over legacy 32x32 ExtractAssociatedIcon
            try
            {
                using (var hi = ShellApp.Icon(path, SizePx))
                    if (hi != null) return Ink.Square(hi, SizePx);
            }
            catch (Exception) { }
            try
            {
                using (var ico = Icon.ExtractAssociatedIcon(path))
                {
                    if (ico == null) return null;
                    using (var raw = ico.ToBitmap())
                        return Ink.Square(raw, SizePx);
                }
            }
            catch (Exception) { return null; }
        }

        static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            var gp = new GraphicsPath();
            float d = r * 2;
            gp.AddArc(x, y, d, d, 180, 90);
            gp.AddArc(x + w - d, y, d, d, 270, 90);
            gp.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            gp.AddArc(x, y + h - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        // Clean, restrained fallback badge when no real executable icon is installed locally
        static Bitmap RenderCleanBadge(string key)
        {
            Color bg;
            string glyph;
            switch (key)
            {
                case "antigravity": bg = Color.FromArgb(46, 56, 88); glyph = "A"; break;
                case "claude": bg = Color.FromArgb(217, 119, 87); glyph = "C"; break;
                case "codex": bg = Color.FromArgb(16, 163, 127); glyph = "CX"; break;
                case "cursor": bg = Color.FromArgb(28, 28, 34); glyph = "CU"; break;
                case "copilot": bg = Color.FromArgb(52, 64, 94); glyph = "CP"; break;
                case "droid": bg = Color.FromArgb(34, 34, 40); glyph = "FD"; break;
                case "gemini": bg = Color.FromArgb(66, 133, 244); glyph = "G"; break;
                case "vscode": bg = Color.FromArgb(0, 122, 204); glyph = "VS"; break;
                case "whatsapp": bg = Color.FromArgb(37, 211, 102); glyph = "WA"; break;
                case "telegram": bg = Color.FromArgb(38, 165, 228); glyph = "TG"; break;
                case "discord": bg = Color.FromArgb(88, 101, 242); glyph = "DC"; break;
                case "teams": bg = Color.FromArgb(98, 100, 167); glyph = "T"; break;
                case "slack": bg = Color.FromArgb(74, 21, 75); glyph = "#"; break;
                case "email": bg = Color.FromArgb(0, 120, 212); glyph = "@"; break;
                case "zen": bg = Color.FromArgb(242, 109, 80); glyph = "Z"; break;
                case "youtube": bg = Color.FromArgb(255, 0, 0); glyph = "▶"; break;
                case "applemusic": bg = Color.FromArgb(250, 36, 60); glyph = "♪"; break;
                case "spotify": bg = Color.FromArgb(29, 185, 84); glyph = "S"; break;
                case "firefox": bg = Color.FromArgb(230, 96, 40); glyph = "FF"; break;
                case "chrome": bg = Color.FromArgb(66, 133, 244); glyph = "CH"; break;
                case "edge": bg = Color.FromArgb(0, 120, 215); glyph = "E"; break;
                default: return null;
            }

            var bmp = new Bitmap(SizePx, SizePx, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.CompositingQuality = CompositingQuality.HighQuality;
                using (var gp = RoundRect(0, 0, SizePx, SizePx, 24))
                using (var br = new SolidBrush(bg))
                    g.FillPath(br, gp);
                float fontSize = glyph.Length > 1 ? 36f : 44f;
                using (var f = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fg = new SolidBrush(Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(glyph, f, fg, new RectangleF(0, glyph == "▶" ? 2 : 0, SizePx, SizePx), sf);
            }
            return bmp;
        }
    }
}
