using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Mousecope;

internal enum LensShape
{
    Circle,
    RoundedSquare
}

internal enum LensQualityMode
{
    Sharpened,
    Smooth,
    Pixelated
}

internal sealed class LensForm : Form
{
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private Bitmap? _captureBuffer;
    private Bitmap? _scaledBuffer;
    private Bitmap? _sharpenedBuffer;
    private int _captureW;
    private int _captureH;

    private float _zoomFactor = 2.0f;
    private int _lensSize = 320;
    private LensShape _shape = LensShape.Circle;
    private LensQualityMode _qualityMode = LensQualityMode.Sharpened;
    private bool _showCrosshair = true;

    public const float MinZoom = 1.5f;
    public const float MaxZoom = 8.0f;
    public const float ZoomStep = 0.5f;

    public float ZoomFactor
    {
        get => _zoomFactor;
        set
        {
            _zoomFactor = Math.Clamp(value, MinZoom, MaxZoom);
            if (Visible) UpdateFrame();
        }
    }

    public int LensSize
    {
        get => _lensSize;
        set
        {
            _lensSize = Math.Clamp(value, 180, 600);
            ApplyGeometry();
        }
    }

    public LensShape Shape
    {
        get => _shape;
        set
        {
            _shape = value;
            ApplyGeometry();
        }
    }

    public LensQualityMode QualityMode
    {
        get => _qualityMode;
        set
        {
            _qualityMode = value;
            if (Visible) UpdateFrame();
        }
    }

    public bool ShowCrosshair
    {
        get => _showCrosshair;
        set => _showCrosshair = value;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOPMOST
                        | NativeMethods.WS_EX_TRANSPARENT
                        | NativeMethods.WS_EX_TOOLWINDOW
                        | NativeMethods.WS_EX_LAYERED
                        | NativeMethods.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    public LensForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.Black;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer,
            true);

        _refreshTimer = new System.Windows.Forms.Timer
        {
            Interval = 16 // ~60 FPS
        };
        _refreshTimer.Tick += (_, _) => UpdateFrame();

        ApplyGeometry();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Full opacity for layered window + exclude from screen capture so no hall-of-mirrors occurs
        NativeMethods.SetLayeredWindowAttributes(Handle, 0, 255, NativeMethods.LWA_ALPHA);
        NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
    }

    private void ApplyGeometry()
    {
        Size = new Size(_lensSize, _lensSize);

        using var path = CreateLensPath(new Rectangle(0, 0, _lensSize, _lensSize));
        var oldRegion = Region;
        Region = new Region(path);
        oldRegion?.Dispose();

        if (Visible)
        {
            UpdateFrame();
        }
    }

    private GraphicsPath CreateLensPath(Rectangle rect)
    {
        var path = new GraphicsPath();
        if (_shape == LensShape.Circle)
        {
            path.AddEllipse(rect);
        }
        else
        {
            int radius = Math.Max(16, rect.Width / 10);
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
        }
        return path;
    }

    public void OpenLens(float initialZoom = 2.0f)
    {
        _zoomFactor = Math.Clamp(initialZoom, MinZoom, MaxZoom);
        UpdatePositionToCursor();

        if (!Visible)
        {
            Show();
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                Left, Top, Width, Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        _refreshTimer.Start();
        UpdateFrame();
    }

    public void CloseLens()
    {
        _refreshTimer.Stop();
        if (Visible)
        {
            Hide();
        }
    }

    private void UpdatePositionToCursor()
    {
        if (!NativeMethods.GetCursorPos(out var pt))
            return;

        int x = pt.X - _lensSize / 2;
        int y = pt.Y - _lensSize / 2;

        if (Left != x || Top != y)
        {
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                x, y, 0, 0,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSIZE);
        }
    }

    private void UpdateFrame()
    {
        if (!Visible || !NativeMethods.GetCursorPos(out var pt))
            return;

        UpdatePositionToCursor();

        int srcW = Math.Max(16, (int)Math.Round(_lensSize / _zoomFactor));
        int srcH = Math.Max(16, (int)Math.Round(_lensSize / _zoomFactor));

        if (_captureBuffer == null || _captureW != srcW || _captureH != srcH)
        {
            _captureBuffer?.Dispose();
            _captureBuffer = new Bitmap(srcW, srcH, PixelFormat.Format32bppPArgb);
            _captureW = srcW;
            _captureH = srcH;
        }

        int srcX = pt.X - srcW / 2;
        int srcY = pt.Y - srcH / 2;

        using (var g = Graphics.FromImage(_captureBuffer))
        {
            g.Clear(Color.Black);
            IntPtr destHdc = g.GetHdc();
            IntPtr desktopHdc = NativeMethods.GetDC(IntPtr.Zero);
            try
            {
                NativeMethods.BitBlt(
                    destHdc, 0, 0, srcW, srcH,
                    desktopHdc, srcX, srcY,
                    NativeMethods.SRCCOPY);
            }
            finally
            {
                NativeMethods.ReleaseDC(IntPtr.Zero, desktopHdc);
                g.ReleaseHdc(destHdc);
            }
        }

        if (_qualityMode == LensQualityMode.Sharpened)
        {
            EnsureOutputBuffers();

            using (var g = Graphics.FromImage(_scaledBuffer!))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(_captureBuffer, new Rectangle(0, 0, _lensSize, _lensSize));
            }

            ApplyCasSharpen(_scaledBuffer!, _sharpenedBuffer!, 0.90f);
        }

        Invalidate();
    }

    private void EnsureOutputBuffers()
    {
        if (_scaledBuffer == null || _scaledBuffer.Width != _lensSize || _scaledBuffer.Height != _lensSize)
        {
            _scaledBuffer?.Dispose();
            _scaledBuffer = new Bitmap(_lensSize, _lensSize, PixelFormat.Format32bppRgb);
        }

        if (_sharpenedBuffer == null || _sharpenedBuffer.Width != _lensSize || _sharpenedBuffer.Height != _lensSize)
        {
            _sharpenedBuffer?.Dispose();
            _sharpenedBuffer = new Bitmap(_lensSize, _lensSize, PixelFormat.Format32bppRgb);
        }
    }

    /// <summary>
    /// Contrast Adaptive Sharpening (CAS) tuned for crisp text and edges without harsh halos.
    /// </summary>
    private static unsafe void ApplyCasSharpen(Bitmap src, Bitmap dst, float sharpness)
    {
        int w = src.Width;
        int h = src.Height;
        var rect = new Rectangle(0, 0, w, h);

        var srcData = src.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        var dstData = dst.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);

        try
        {
            byte* sBase = (byte*)srcData.Scan0;
            byte* dBase = (byte*)dstData.Scan0;
            int sStride = srcData.Stride;
            int dStride = dstData.Stride;

            // Peak negative weight: higher sharpness -> stronger edge tightening
            float peak = -1.0f / (8.0f - 3.0f * Math.Clamp(sharpness, 0f, 1f));

            // Copy top and bottom border rows directly
            Buffer.MemoryCopy(sBase, dBase, dStride, w * 4);
            Buffer.MemoryCopy(sBase + (h - 1) * sStride, dBase + (h - 1) * dStride, dStride, w * 4);

            for (int y = 1; y < h - 1; y++)
            {
                byte* rowPrev = sBase + (y - 1) * sStride;
                byte* rowCurr = sBase + y * sStride;
                byte* rowNext = sBase + (y + 1) * sStride;
                byte* rowDst = dBase + y * dStride;

                // Left and right border pixels
                *(uint*)rowDst = *(uint*)rowCurr;
                *(uint*)(rowDst + (w - 1) * 4) = *(uint*)(rowCurr + (w - 1) * 4);

                for (int x = 1; x < w - 1; x++)
                {
                    int idx = x * 4;
                    int idxL = idx - 4;
                    int idxR = idx + 4;

                    for (int c = 0; c < 3; c++)
                    {
                        float e = rowCurr[idx + c];
                        float b = rowPrev[idx + c];
                        float d = rowCurr[idxL + c];
                        float f = rowCurr[idxR + c];
                        float g = rowNext[idx + c];

                        float mn = e;
                        if (b < mn) mn = b;
                        if (d < mn) mn = d;
                        if (f < mn) mn = f;
                        if (g < mn) mn = g;

                        float mx = e;
                        if (b > mx) mx = b;
                        if (d > mx) mx = d;
                        if (f > mx) mx = f;
                        if (g > mx) mx = g;

                        float distToEdge = MathF.Min(mn, 255f - mx);
                        float amp = MathF.Sqrt(distToEdge / MathF.Max(mx, 1f));
                        float weight = amp * peak;

                        float val = (e + weight * (b + d + f + g)) / (1f + 4f * weight);
                        if (val < 0f) val = 0f;
                        else if (val > 255f) val = 255f;

                        rowDst[idx + c] = (byte)(val + 0.5f);
                    }

                    rowDst[idx + 3] = 255;
                }
            }
        }
        finally
        {
            src.UnlockBits(srcData);
            dst.UnlockBits(dstData);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;

        if (_qualityMode == LensQualityMode.Sharpened && _sharpenedBuffer != null)
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImageUnscaled(_sharpenedBuffer, 0, 0);
            g.CompositingMode = CompositingMode.SourceOver;
        }
        else if (_captureBuffer != null)
        {
            g.InterpolationMode = _qualityMode == LensQualityMode.Smooth
                ? InterpolationMode.HighQualityBicubic
                : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingQuality = CompositingQuality.HighSpeed;

            g.DrawImage(_captureBuffer, new Rectangle(0, 0, _lensSize, _lensSize));
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Subtle crosshair at center
        if (_showCrosshair)
        {
            int cx = _lensSize / 2;
            int cy = _lensSize / 2;
            using var shadowPen = new Pen(Color.FromArgb(140, 0, 0, 0), 3f);
            using var lightPen = new Pen(Color.FromArgb(190, 255, 255, 255), 1.2f);
            g.DrawLine(shadowPen, cx - 8, cy, cx + 8, cy);
            g.DrawLine(shadowPen, cx, cy - 8, cx, cy + 8);
            g.DrawLine(lightPen, cx - 7, cy, cx + 7, cy);
            g.DrawLine(lightPen, cx, cy - 7, cx, cy + 7);
        }

        // Crisp outer & inner border ring
        using var outerPath = CreateLensPath(new Rectangle(1, 1, _lensSize - 3, _lensSize - 3));
        using var outerPen = new Pen(Color.FromArgb(220, 30, 30, 30), 3f);
        using var accentPen = new Pen(Color.FromArgb(230, 0, 153, 255), 1.5f);
        g.DrawPath(outerPen, outerPath);
        g.DrawPath(accentPen, outerPath);

        // Zoom level badge at the bottom center
        string label = $"{_zoomFactor:0.0}x";
        using var font = new Font("Segoe UI", 9f, FontStyle.Bold);
        var textSize = g.MeasureString(label, font);
        int badgeW = (int)Math.Ceiling(textSize.Width) + 12;
        int badgeH = (int)Math.Ceiling(textSize.Height) + 4;
        int badgeX = (_lensSize - badgeW) / 2;
        int badgeY = _lensSize - badgeH - 12;

        using var badgePath = new GraphicsPath();
        int r = badgeH / 2;
        badgePath.AddArc(badgeX, badgeY, r * 2, r * 2, 90, 180);
        badgePath.AddArc(badgeX + badgeW - r * 2, badgeY, r * 2, r * 2, 270, 180);
        badgePath.CloseFigure();

        using var badgeBg = new SolidBrush(Color.FromArgb(185, 20, 20, 24));
        using var badgeText = new SolidBrush(Color.White);
        g.FillPath(badgeBg, badgePath);
        g.DrawString(label, font, badgeText, badgeX + 6, badgeY + 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
            _captureBuffer?.Dispose();
            _scaledBuffer?.Dispose();
            _sharpenedBuffer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
