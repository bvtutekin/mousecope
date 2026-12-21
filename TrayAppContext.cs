using System.Drawing.Drawing2D;

namespace Mousecope;

internal sealed class TrayAppContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly LensForm _lensForm;
    private readonly KeyboardHook _keyboardHook;
    private readonly MouseHook _mouseHook;
    private readonly Icon _appIcon;

    private float _lastZoom = 2.0f;

    public TrayAppContext()
    {
        _appIcon = CreateMagnifierIcon();
        _lensForm = new LensForm();
        _ = _lensForm.Handle; // Ensure window handle exists for BeginInvoke before first Show()

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "Mousecope (Numpad + to open/zoom)",
            Visible = true
        };

        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ToggleLens();
            }
        };

        _keyboardHook = new KeyboardHook
        {
            KeyDownHandler = HandleGlobalKeyDown
        };

        _mouseHook = new MouseHook
        {
            MouseWheelHandler = HandleGlobalMouseWheel
        };

        _trayIcon.ShowBalloonTip(
            3500,
            "Mousecope is running",
            "Numpad + : Open / zoom in\nMouse Wheel : Zoom in / out while open\nNumpad - or Esc : Close",
            ToolTipIcon.Info);
    }

    private bool HandleGlobalKeyDown(int vkCode)
    {
        if (vkCode == NativeMethods.VK_ADD)
        {
            _lensForm.BeginInvoke(OnNumpadPlus);
            return true;
        }

        if (_lensForm.Visible)
        {
            if (vkCode == NativeMethods.VK_SUBTRACT)
            {
                _lensForm.BeginInvoke(OnNumpadMinus);
                return true;
            }

            if (vkCode == NativeMethods.VK_ESCAPE)
            {
                _lensForm.BeginInvoke(_lensForm.CloseLens);
                return true;
            }
        }

        return false;
    }

    private bool HandleGlobalMouseWheel(int delta)
    {
        if (!_lensForm.Visible)
            return false;

        if (delta > 0)
        {
            _lensForm.BeginInvoke(ZoomIn);
        }
        else
        {
            _lensForm.BeginInvoke(OnNumpadMinus);
        }

        return true;
    }

    private void OnNumpadPlus()
    {
        if (!_lensForm.Visible)
        {
            _lensForm.OpenLens(_lastZoom);
            return;
        }

        ZoomIn();
    }

    private void ZoomIn()
    {
        if (!_lensForm.Visible)
            return;

        float nextZoom = Math.Min(LensForm.MaxZoom, _lensForm.ZoomFactor + LensForm.ZoomStep);
        _lensForm.ZoomFactor = nextZoom;
        _lastZoom = nextZoom;
    }

    private void OnNumpadMinus()
    {
        if (!_lensForm.Visible)
            return;

        float nextZoom = _lensForm.ZoomFactor - LensForm.ZoomStep;
        if (nextZoom < LensForm.MinZoom)
        {
            _lastZoom = 2.0f;
            _lensForm.CloseLens();
        }
        else
        {
            _lensForm.ZoomFactor = nextZoom;
            _lastZoom = nextZoom;
        }
    }

    private void ToggleLens()
    {
        if (_lensForm.Visible)
            _lensForm.CloseLens();
        else
            _lensForm.OpenLens(_lastZoom);
    }

    private static Icon CreateMagnifierIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            // Handle
            using var handlePen = new Pen(Color.FromArgb(255, 220, 225, 235), 4.2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(handlePen, 20, 20, 28, 28);

            // Lens glass
            using var glassBrush = new SolidBrush(Color.FromArgb(215, 0, 153, 255));
            using var rimPen = new Pen(Color.White, 2.8f);
            g.FillEllipse(glassBrush, 4, 4, 18, 18);
            g.DrawEllipse(rimPen, 4, 4, 18, 18);

            // Plus sign inside glass
            using var plusPen = new Pen(Color.White, 2.2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(plusPen, 13, 9, 13, 17);
            g.DrawLine(plusPen, 9, 13, 17, 13);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _mouseHook.Dispose();
            _keyboardHook.Dispose();
            _lensForm.CloseLens();
            _lensForm.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _appIcon.Dispose();
        }
        base.Dispose(disposing);
    }
}
