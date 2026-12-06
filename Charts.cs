using Microsoft.Maui.Graphics;

namespace FoodExpiryApp;

public class LineChartDrawable : IDrawable
{
    public float[] Values { get; set; } = Array.Empty<float>();
    public string[] Labels { get; set; } = Array.Empty<string>();
    public Color AccentColor { get; set; } = Colors.Purple;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (Values == null || Values.Length < 2) return;
        float pl = 25, pb = 20;
        float w = dirtyRect.Width - pl, h = dirtyRect.Height - pb;
        float max = Values.Max(); if (max == 0) max = 1;
        max = (float)(Math.Ceiling(max / 10.0) * 10); if (max == 0) max = 10;

        canvas.FontSize = 9; canvas.FontColor = Colors.Gray;
        canvas.StrokeSize = 0.5f; canvas.StrokeColor = Colors.Gray.WithAlpha(0.2f);
        for (int i = 0; i <= 3; i++) {
            float y = h - (i * (h / 3)); float val = (i * (max / 3));
            canvas.DrawLine(pl, y, dirtyRect.Width, y);
            canvas.DrawString(val.ToString("F0"), 0, y - 5, pl - 5, 10, HorizontalAlignment.Right, VerticalAlignment.Center);
        }

        float stepX = w / (Values.Length - 1);
        var path = new PathF(); path.MoveTo(pl, h - (Values[0] / max * h));
        for (int i = 1; i < Values.Length; i++) path.LineTo(pl + i * stepX, h - (Values[i] / max * h));
        var fill = new PathF(path); fill.LineTo(dirtyRect.Width, h); fill.LineTo(pl, h); fill.Close();
        
        canvas.FillColor = AccentColor.WithAlpha(0.2f); canvas.FillPath(fill);
        canvas.StrokeSize = 3; canvas.StrokeColor = AccentColor; canvas.StrokeLineJoin = LineJoin.Round; canvas.DrawPath(path);

        canvas.FillColor = Colors.White;
        for (int i = 0; i < Values.Length; i++) {
            float x = pl + i * stepX, y = h - (Values[i] / max * h);
            canvas.FillCircle(x, y, 4);
            if (i < Labels.Length) { canvas.FontColor = Colors.Gray; canvas.DrawString(Labels[i], x - 15, h + 5, 30, 15, HorizontalAlignment.Center, VerticalAlignment.Top); }
        }
    }
}

public class DonutChartDrawable : IDrawable
{
    public float[] Values { get; set; } = Array.Empty<float>();
    public Color[] Colors { get; set; } = Array.Empty<Color>();
    public Color BackgroundColor { get; set; } = Color.FromArgb("#201D28");
    public string EmptyMessage { get; set; } = "Нет данных";

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
            return;

        float cx = dirtyRect.Center.X;
        float cy = dirtyRect.Center.Y;
        float radius = Math.Min(dirtyRect.Width, dirtyRect.Height) * 0.43f;
        float innerRadius = radius * 0.62f;

        var validValues = (Values ?? Array.Empty<float>())
            .Where(value => float.IsFinite(value) && value > 0)
            .ToArray();
        float total = validValues.Sum();

        if (validValues.Length == 0 || total <= 0 || Colors == null || Colors.Length == 0)
        {
            canvas.StrokeColor = BackgroundColor.WithAlpha(0.9f);
            canvas.StrokeSize = Math.Max(8, radius * 0.22f);
            canvas.DrawCircle(cx, cy, radius - canvas.StrokeSize / 2);

            canvas.FontSize = 11;
            canvas.FontColor = Microsoft.Maui.Graphics.Colors.Gray;
            canvas.DrawString(EmptyMessage, cx - radius, cy - 9, radius * 2, 18,
                HorizontalAlignment.Center, VerticalAlignment.Center);
            return;
        }

        float startAngle = -90f;
        for (int i = 0; i < validValues.Length; i++)
        {
            float sweepAngle = validValues[i] / total * 360f;
            if (sweepAngle <= 0)
                continue;

            canvas.FillColor = Colors[i % Colors.Length];
            var segment = new PathF();
            segment.MoveTo(cx, cy);
            segment.AddArc(
                cx - radius,
                cy - radius,
                radius * 2,
                radius * 2,
                startAngle,
                startAngle + sweepAngle,
                true);
            segment.Close();
            canvas.FillPath(segment);
            startAngle += sweepAngle;
        }

        canvas.FillColor = BackgroundColor;
        canvas.FillCircle(cx, cy, innerRadius);

        canvas.FontSize = 16;
        canvas.FontColor = Microsoft.Maui.Graphics.Colors.White;
        canvas.DrawString(((int)total).ToString(), cx - innerRadius, cy - 12,
            innerRadius * 2, 24, HorizontalAlignment.Center, VerticalAlignment.Center);
    }
}

public class CostChartDrawable : IDrawable
{
    public float[] Values { get; set; } = Array.Empty<float>();
    public string[] Labels { get; set; } = Array.Empty<string>();
    public Color AccentColor { get; set; } = Colors.Purple;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (Values == null || Values.Length < 2) return;
        float pl = 25, pb = 20;
        float w = dirtyRect.Width - pl, h = dirtyRect.Height - pb;
        float max = Values.Max(); if (max == 0) max = 1;

        canvas.FontSize = 9; canvas.FontColor = Colors.Gray;
        canvas.StrokeSize = 0.5f; canvas.StrokeColor = Colors.Gray.WithAlpha(0.2f);
        
        canvas.DrawLine(pl, 0, pl, h);
        canvas.DrawLine(pl, h, dirtyRect.Width, h);

        for (int i = 0; i <= 2; i++) {
            float y = h - (i * (h / 2)); float val = (i * (max / 2));
            canvas.DrawString(val.ToString("F0"), 0, y - 5, pl - 5, 10, HorizontalAlignment.Right, VerticalAlignment.Center);
            if (i > 0) canvas.DrawLine(pl, y, dirtyRect.Width, y);
        }

        float stepX = w / (Values.Length - 1);
        var path = new PathF(); path.MoveTo(pl, h - (Values[0] / max * h));
        for (int i = 1; i < Values.Length; i++) path.LineTo(pl + i * stepX, h - (Values[i] / max * h));
        
        var fill = new PathF(path); fill.LineTo(dirtyRect.Width, h); fill.LineTo(pl, h); fill.Close();
        canvas.FillColor = AccentColor.WithAlpha(0.2f); canvas.FillPath(fill);
        
        canvas.StrokeSize = 2; canvas.StrokeColor = AccentColor; canvas.DrawPath(path);

        for (int i = 0; i < Labels.Length; i++) {
            float x = pl + i * stepX;
            canvas.DrawString(Labels[i], x - 15, h + 5, 30, 15, HorizontalAlignment.Center, VerticalAlignment.Top);
        }
    }
}
