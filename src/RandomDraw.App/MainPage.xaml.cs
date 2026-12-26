using System.Numerics;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.UI;

namespace RandomDraw_App;

public sealed partial class MainPage : Page
{
    private CanvasTextFormat? _digitFormat;

    public MainPage()
    {
        InitializeComponent();
    }

    private void SpikeCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        Microsoft.Graphics.Canvas.CanvasDrawingSession ds = args.DrawingSession;
        ds.Clear(Color.FromArgb(255, 15, 16, 18));

        _digitFormat ??= new CanvasTextFormat
        {
            FontFamily = "Bahnschrift",
            FontSize = 26,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = CanvasHorizontalAlignment.Center,
            VerticalAlignment = CanvasVerticalAlignment.Center,
            WordWrapping = CanvasWordWrapping.NoWrap,
        };

        const int columns = 11;
        const int rows = 4;
        float pad = 44;
        float gap = 10;
        float cellW = (float)((sender.Size.Width - pad * 2 - gap * (columns - 1)) / columns);
        float cellH = (float)((sender.Size.Height - pad * 2 - gap * (rows - 1)) / rows);
        float tileW = MathF.Min(cellW, cellH * 0.82f);
        float tileH = MathF.Min(cellH, tileW * 1.38f);

        for (int i = 0; i < 44; i++)
        {
            int row = i / columns;
            int col = i % columns;
            float x = pad + col * (cellW + gap) + (cellW - tileW) / 2;
            float y = pad + row * (cellH + gap) + (cellH - tileH) / 2;
            var front = new Rect(x, y, tileW, tileH);

            ds.FillRoundedRectangle(new Rect(x, y + 7, tileW, tileH), 7, 7, Color.FromArgb(90, 0, 0, 0));
            ds.FillRoundedRectangle(new Rect(x, y + 4, tileW, tileH), 7, 7, Color.FromArgb(255, 54, 57, 61));
            using var brush = new CanvasLinearGradientBrush(ds, Color.FromArgb(255, 68, 72, 78), Color.FromArgb(255, 35, 38, 42))
            {
                StartPoint = new Vector2(0, y),
                EndPoint = new Vector2(0, y + tileH),
            };
            ds.FillRoundedRectangle(front, 7, 7, brush);
            ds.DrawRoundedRectangle(new Rect(x + 0.5, y + 0.5, tileW - 1, tileH - 1), 7, 7, Color.FromArgb(80, 255, 255, 255), 1);

            using var layout = new CanvasTextLayout(ds, $"{i + 1:00}", _digitFormat, 200, 100);
            ds.DrawTextLayout(layout, x + tileW / 2 - 100, y + tileH / 2 - 50, Color.FromArgb(255, 236, 232, 223));
        }
    }
}
