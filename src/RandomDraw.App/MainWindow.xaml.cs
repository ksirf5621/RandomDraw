using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace RandomDraw_App;

/// <summary>
/// Hosts the custom title bar and the single MainPage. Window sizing is DPI-aware and stays
/// inside the display work area, so the same build is usable at 100% and 125–150% scaling.
/// </summary>
public sealed partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        ConfigureWindow();

        RootFrame.Navigate(typeof(GlassHostPage));
    }

    private void ConfigureWindow()
    {
        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        AppWindow appWindow = AppWindow;
        double scale = GetDpiForWindow(hwnd) / 96.0;
        if (scale <= 0)
        {
            scale = 1;
        }

        DisplayArea display = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary);
        RectInt32 work = display.WorkArea;
        int width = (int)Math.Round(1440 * scale);
        int height = (int)Math.Round(900 * scale);
        width = Math.Clamp(width, Math.Min(work.Width, 1), work.Width - 24);
        height = Math.Clamp(height, Math.Min(work.Height, 1), work.Height - 24);

        int x = work.X + (work.Width - width) / 2;
        int y = work.Y + (work.Height - height) / 2;
        appWindow.MoveAndResize(new RectInt32(x, y, width, height));

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            AppWindowTitleBar bar = appWindow.TitleBar;
            bar.ButtonBackgroundColor = Colors.Transparent;
            bar.ButtonInactiveBackgroundColor = Colors.Transparent;
            bar.ButtonForegroundColor = Color.FromArgb(255, 186, 193, 200);
            bar.ButtonInactiveForegroundColor = Color.FromArgb(255, 110, 118, 126);
            bar.ButtonHoverBackgroundColor = Color.FromArgb(28, 255, 255, 255);
            bar.ButtonHoverForegroundColor = Color.FromArgb(255, 236, 238, 240);
            bar.ButtonPressedBackgroundColor = Color.FromArgb(42, 255, 255, 255);
            bar.ButtonPressedForegroundColor = Color.FromArgb(255, 236, 238, 240);
        }
    }
}
