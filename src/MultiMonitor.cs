using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Tepi
{
    // Multi-monitor support:
    // - Island mirror windows stay 100% in sync with the primary controller via Present(),
    //   compositing premultiplied BGRA pixels directly over a cached HD backdrop so it is
    //   sharp (no GDI+ resampling blur), fast (no per-frame Flush/DrawImage), and never hollow.
    // - Extra interactive DockWindow instances run on secondary monitors per dockbar.monitor.
    partial class Island
    {
        const int WsExTransparent = 0x20;
        const string MonitorAll = "all";
        readonly List<IslandMirrorForm> mirrorWins = new List<IslandMirrorForm>();
        readonly List<DockWindow> dockMirrors = new List<DockWindow>();
        DibCanvas mirrorSurface, mirrorBgSurface;
        Bitmap mirrorBgCanvas;
        Graphics mirrorBgG;
        int mirrorW, mirrorH;
        int[] srcRowBuf, bgRowBuf, dstRowBuf;
        string mirrorBgKey = "";
        int lastMirrorLeft, lastMirrorTop, lastMirrorW, lastMirrorH;
        bool hasMirrorFrame;

        bool AllMonitorsOn { get { return settings.Get("monitor", "") == MonitorAll; } }
        bool DockAllMonitorsOn { get { return settings.Get("dockbar.monitor", settings.Get("monitor", "")) == MonitorAll; } }

        Screen DockPrimaryScreen()
        {
            string want = settings.Get("dockbar.monitor", "");
            if (want.Length > 0 && want != MonitorAll)
                foreach (var s in Screen.AllScreens)
                    if (s.DeviceName == want) return s;
            return null;
        }

        sealed class IslandMirrorForm : Form
        {
            public Rectangle BoundsPx;

            public IslandMirrorForm(Rectangle bounds)
            {
                BoundsPx = bounds;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                SetBounds(bounds.Left, bounds.Top, 1, 1);
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST | WsExTransparent;
                    return cp;
                }
            }

            protected override bool ShowWithoutActivation { get { return true; } }
            protected override void OnPaintBackground(PaintEventArgs e) { }
            protected override void OnPaint(PaintEventArgs e) { }
        }

        void RefreshMirrors()
        {
            DisposeMirrors();
            if (!AllMonitorsOn) return;
            var screens = Screen.AllScreens;
            if (screens.Length <= 1) return;
            foreach (var s in screens)
            {
                IntPtr mh = Native.MonitorFromPoint(new Native.POINT(s.Bounds.Left + s.Bounds.Width / 2, s.Bounds.Top + s.Bounds.Height / 2), 2);
                if (mh == monitorHandle) continue;
                var m = new IslandMirrorForm(s.Bounds);
                m.CreateControl();
                var _ = m.Handle;
                if (onScreen)
                {
                    Native.ShowWindow(m.Handle, Native.SW_SHOWNOACTIVATE);
                    Native.SetWindowPos(m.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                }
                mirrorWins.Add(m);
            }
            if (hasMirrorFrame && onScreen && surface != null)
                SyncMirrors(lastMirrorLeft, lastMirrorTop, lastMirrorW, lastMirrorH);
        }

        void RefreshDockMirrors()
        {
            DisposeDockMirrors();
            if (!DockAllMonitorsOn || !DockBarOn) return;
            var screens = Screen.AllScreens;
            if (screens.Length <= 1) return;
            var chosen = DockPrimaryScreen();
            IntPtr skipMon = chosen != null
                ? Native.MonitorFromPoint(new Native.POINT(chosen.Bounds.Left + chosen.Bounds.Width / 2, chosen.Bounds.Top + chosen.Bounds.Height / 2), 2)
                : monitorHandle;
            foreach (var s in screens)
            {
                IntPtr mh = Native.MonitorFromPoint(new Native.POINT(s.Bounds.Left + s.Bounds.Width / 2, s.Bounds.Top + s.Bounds.Height / 2), 2);
                if (mh == skipMon) continue;
                var dm = new DockWindow(this, mh, s.Bounds);
                dm.Show();
                dockMirrors.Add(dm);
            }
        }

        void DisposeDockMirrors()
        {
            foreach (var dm in dockMirrors)
            {
                try { if (!dm.IsDisposed) dm.Shutdown(); }
                catch (Exception) { }
            }
            dockMirrors.Clear();
        }

        void EnsureMirrorSurface(int w, int h)
        {
            int targetW = Math.Max(w, canvasW), targetH = Math.Max(h, canvasH);
            if (mirrorSurface != null && mirrorBgSurface != null && mirrorW >= targetW && mirrorH >= targetH) return;
            FreeMirrorSurface();
            mirrorSurface = new DibCanvas(targetW, targetH);
            mirrorBgSurface = new DibCanvas(targetW, targetH);
            mirrorBgCanvas = mirrorBgSurface.Wrap();
            mirrorBgG = Graphics.FromImage(mirrorBgCanvas);
            mirrorBgG.SmoothingMode = SmoothingMode.AntiAlias;
            mirrorBgG.PixelOffsetMode = PixelOffsetMode.HighQuality;
            mirrorBgG.CompositingQuality = CompositingQuality.HighQuality;
            mirrorW = targetW;
            mirrorH = targetH;
            mirrorBgKey = "";
            srcRowBuf = new int[targetW];
            bgRowBuf = new int[targetW];
            dstRowBuf = new int[targetW];
        }

        void FreeMirrorSurface()
        {
            if (mirrorBgG != null) { mirrorBgG.Dispose(); mirrorBgG = null; }
            if (mirrorBgCanvas != null) { mirrorBgCanvas.Dispose(); mirrorBgCanvas = null; }
            if (mirrorBgSurface != null) { mirrorBgSurface.Dispose(); mirrorBgSurface = null; }
            if (mirrorSurface != null) { mirrorSurface.Dispose(); mirrorSurface = null; }
            srcRowBuf = bgRowBuf = dstRowBuf = null;
            mirrorBgKey = "";
            mirrorW = 0;
            mirrorH = 0;
        }

        static GraphicsPath MirrorPillPath(RectangleF r, float radius)
        {
            var gp = new GraphicsPath();
            float rad = Math.Max(1f, Math.Min(radius, Math.Min(r.Width, r.Height) / 2f));
            float d = rad * 2f;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        void EnsureMirrorBackdrop(int w, int h)
        {
            string key = string.Concat(
                w, ",", h, "|",
                lastShellPx.X, ",", lastShellPx.Y, ",", lastShellPx.Width, ",", lastShellPx.Height, "|",
                (int)Math.Round(lastRadius * scale * 2), "|",
                bubbleRect.IsEmpty ? "" : string.Concat((int)Math.Round(bubbleRect.X * scale), ",", (int)Math.Round(bubbleRect.Y * scale), ",", (int)Math.Round(bubbleRect.Width * scale)), "|",
                Ink.Base.IsDark ? "D" : "L");
            if (key == mirrorBgKey) return;
            mirrorBgKey = key;

            mirrorBgG.SetClip(new Rectangle(0, 0, w, h));
            mirrorBgG.CompositingMode = CompositingMode.SourceCopy;
            mirrorBgG.Clear(Color.Transparent);
            mirrorBgG.CompositingMode = CompositingMode.SourceOver;

            Color baseBg = Ink.Base.IsDark ? Color.FromArgb(248, 18, 18, 22) : Color.FromArgb(248, 246, 246, 249);
            Color border = Ink.Base.IsDark ? Color.FromArgb(56, 255, 255, 255) : Color.FromArgb(40, 0, 0, 0);
            var pillRect = new RectangleF(lastShellPx.X, lastShellPx.Y, lastShellPx.Width, lastShellPx.Height);
            using (var gp = MirrorPillPath(pillRect, lastRadius * scale))
            using (var br = new SolidBrush(baseBg))
            using (var pen = new Pen(border, Math.Max(1f, scale)))
            {
                mirrorBgG.FillPath(br, gp);
                mirrorBgG.DrawPath(pen, gp);
            }
            if (!bubbleRect.IsEmpty)
            {
                var brPx = new RectangleF(bubbleRect.X * scale, bubbleRect.Y * scale, bubbleRect.Width * scale, bubbleRect.Height * scale);
                using (var br = new SolidBrush(baseBg))
                using (var pen = new Pen(border, Math.Max(1f, scale)))
                {
                    mirrorBgG.FillEllipse(br, brPx);
                    mirrorBgG.DrawEllipse(pen, brPx);
                }
            }
            mirrorBgG.ResetClip();
            mirrorBgG.Flush(FlushIntention.Sync);
        }

        // Exact premultiplied BGRA SourceOver composite (zero blur, identical sharpness to primary window)
        void CompositeMirror(int w, int h)
        {
            int srcStride = canvasW * 4;
            int dstStride = mirrorW * 4;
            long srcBase = surface.Bits.ToInt64();
            long bgBase = mirrorBgSurface.Bits.ToInt64();
            long dstBase = mirrorSurface.Bits.ToInt64();
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(new IntPtr(srcBase + (long)y * srcStride), srcRowBuf, 0, w);
                Marshal.Copy(new IntPtr(bgBase + (long)y * dstStride), bgRowBuf, 0, w);
                for (int x = 0; x < w; x++)
                {
                    uint s = unchecked((uint)srcRowBuf[x]);
                    uint sa = s >> 24;
                    if (sa == 255) { dstRowBuf[x] = srcRowBuf[x]; continue; }
                    if (sa == 0) { dstRowBuf[x] = bgRowBuf[x]; continue; }
                    uint b = unchecked((uint)bgRowBuf[x]);
                    uint inv = 255 - sa;
                    uint da = b >> 24;
                    uint oa = sa + ((da * inv + 127) / 255);
                    uint sr = (s >> 16) & 255, sg = (s >> 8) & 255, sb = s & 255;
                    uint br = (b >> 16) & 255, bg = (b >> 8) & 255, bb = b & 255;
                    uint or = sr + ((br * inv + 127) / 255);
                    uint og = sg + ((bg * inv + 127) / 255);
                    uint ob = sb + ((bb * inv + 127) / 255);
                    if (or > 255) or = 255;
                    if (og > 255) og = 255;
                    if (ob > 255) ob = 255;
                    dstRowBuf[x] = unchecked((int)((oa << 24) | (or << 16) | (og << 8) | ob));
                }
                Marshal.Copy(dstRowBuf, 0, new IntPtr(dstBase + (long)y * dstStride), w);
            }
        }

        void SyncMirrors(int left, int top, int w, int h)
        {
            lastMirrorLeft = left;
            lastMirrorTop = top;
            lastMirrorW = w;
            lastMirrorH = h;
            hasMirrorFrame = true;
            if (!AllMonitorsOn || mirrorWins.Count == 0 || surface == null || w <= 0 || h <= 0) return;

            IntPtr srcDc = surface.Dc;
            if (paneFrame && !lastShellPx.IsEmpty)
            {
                EnsureMirrorSurface(w, h);
                EnsureMirrorBackdrop(w, h);
                CompositeMirror(w, h);
                srcDc = mirrorSurface.Dc;
            }

            int dx = left - monitorPx.Left;
            int dy = top - monitorPx.Top;
            var from = new Native.POINT(0, 0);
            var extent = new Native.SIZE(w, h);
            var mix = new Native.BLENDFUNCTION { AlphaFormat = 1, SourceConstantAlpha = (byte)(255 * Ease.Clamp01(opacity.Value)) };
            foreach (var m in mirrorWins)
            {
                if (m.IsDisposed || !m.IsHandleCreated) continue;
                Rectangle mb = m.BoundsPx;
                int mx, my;
                if (monitorPx.Width > 0 && Math.Abs(mb.Width - monitorPx.Width) > 2)
                {
                    float frac = (dx + w / 2f) / monitorPx.Width;
                    mx = mb.Left + (int)Math.Round(frac * mb.Width - w / 2f);
                }
                else mx = mb.Left + dx;
                my = mb.Top + dy;
                var at = new Native.POINT(mx, my);
                Native.UpdateLayeredWindow(m.Handle, IntPtr.Zero, ref at, ref extent, srcDc, ref from, 0, ref mix, Native.ULW_ALPHA);
            }
        }

        void SyncMirrorsVisible(bool show)
        {
            if (mirrorWins.Count == 0) return;
            foreach (var m in mirrorWins)
            {
                if (m.IsDisposed || !m.IsHandleCreated) continue;
                Native.ShowWindow(m.Handle, show ? Native.SW_SHOWNOACTIVATE : Native.SW_HIDE);
                if (show)
                    Native.SetWindowPos(m.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
            if (show && hasMirrorFrame) SyncMirrors(lastMirrorLeft, lastMirrorTop, lastMirrorW, lastMirrorH);
        }

        void KeepMirrorsOnTop()
        {
            foreach (var m in mirrorWins)
                if (!m.IsDisposed && m.IsHandleCreated)
                    Native.SetWindowPos(m.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        void DisposeMirrors()
        {
            foreach (var m in mirrorWins)
            {
                try { if (!m.IsDisposed) m.Dispose(); }
                catch (Exception) { }
            }
            mirrorWins.Clear();
            FreeMirrorSurface();
        }
    }
}
