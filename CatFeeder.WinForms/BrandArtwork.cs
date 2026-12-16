using System.Drawing.Drawing2D;

namespace CatFeeder.WinForms;

/// <summary>Embedded illustrations used by the interface.</summary>
public static class BrandArtwork
{
    private static Bitmap Load(string file)
    {
        using var stream = typeof(BrandArtwork).Assembly.GetManifestResourceStream(
            "CatFeeder.WinForms.Resources.Lapka.Brand." + file)
            ?? throw new InvalidOperationException("Не найден ресурс " + file);
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    private static readonly Lazy<Bitmap> Mark = new(() => Load("mark.png"));
    private static readonly Lazy<Bitmap> Login = new(() => Load("login.png"));
    private static readonly Lazy<Bitmap> Empty = new(() => Load("empty.png"));
    private static readonly Lazy<Bitmap> Rest = new(() =>
    {
        using var stream = typeof(BrandArtwork).Assembly.GetManifestResourceStream(
            "CatFeeder.WinForms.Resources.Lapka.Cat.cat-rest.png")
            ?? throw new InvalidOperationException("Не найден рисунок кота.");
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    });
    private static readonly Rectangle MarkBounds = Rectangle.FromLTRB(55, 282, 968, 742);

    private static RectangleF Fit(RectangleF bounds, float width, float height)
    {
        float scale = Math.Min(bounds.Width / width, bounds.Height / height);
        float w = width * scale, h = height * scale;
        return new RectangleF(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
    }

    public static void DrawMark(Graphics graphics, RectangleF bounds)
    {
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var target = Fit(bounds, MarkBounds.Width, MarkBounds.Height);
        graphics.DrawImage(Mark.Value, target, MarkBounds, GraphicsUnit.Pixel);
        graphics.Restore(state);
    }

    public static void DrawEmpty(Graphics graphics, RectangleF bounds)
    {
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(Empty.Value, Fit(bounds, Empty.Value.Width, Empty.Value.Height));
        graphics.Restore(state);
    }

    public static void DrawRest(Graphics graphics, RectangleF bounds)
    {
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var source = Rectangle.FromLTRB(80, 224, 1456, 1311);
        graphics.DrawImage(Rest.Value, Fit(bounds, source.Width, source.Height), source, GraphicsUnit.Pixel);
        graphics.Restore(state);
    }

    public static void DrawLogin(Graphics graphics, RectangleF bounds)
    {
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        // The entire portrait stays visible, including the tail and face.
        graphics.DrawImage(Login.Value, Fit(bounds, Login.Value.Width, Login.Value.Height));
        graphics.Restore(state);
    }
}

public sealed class BrandEmptyView : Control
{
    private readonly string _title, _description;
    private readonly bool _history;

    public BrandEmptyView(string title, string description, bool history = false)
    {
        _title = title; _description = description; _history = history;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AccessibleName = title + ". " + description;
        BackColor = LapkaTheme.Background;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        float s = DeviceDpi / 96f;
        int artHeight = Math.Min((int)(180 * s), Math.Max(0, Height - (int)(90 * s)));
        if (artHeight > 0)
        {
            var art = new RectangleF(0, 0, Width, artHeight);
            if (_history) BrandArtwork.DrawRest(e.Graphics, art);
            else BrandArtwork.DrawEmpty(e.Graphics, art);
        }
        using var titleFont = LapkaTheme.Font(15, true);
        using var bodyFont = LapkaTheme.Font(11);
        TextRenderer.DrawText(e.Graphics, _title, titleFont,
            new Rectangle(4, artHeight, Math.Max(0, Width - 8), (int)(34 * s)), LapkaTheme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, _description, bodyFont,
            new Rectangle(8, artHeight + (int)(36 * s), Math.Max(0, Width - 16), Math.Max(0, Height - artHeight - (int)(36 * s))),
            LapkaTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak);
    }
}

internal sealed class LoginArtwork : Control
{
    internal LoginArtwork()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = LapkaTheme.Peach;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Кот на подоконнике";
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        BrandArtwork.DrawLogin(e.Graphics, ClientRectangle);
    }
}

