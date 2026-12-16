using System.Drawing.Drawing2D;

namespace CatFeeder.WinForms.Visualization.Cat;

public enum CatPose
{
    Idle,
    Blink,
    Alert,
    Lean,
    Eat,
    Chew,
    Rest
}

/// <summary>Draws the original poses on their shared 1536 by 1536 canvas.</summary>
public sealed class CatRenderer : IDisposable
{
    private const string ResourcePrefix = "CatFeeder.WinForms.Resources.Lapka.Cat.cat-";
    private readonly Dictionary<CatPose, Bitmap> images = new();

    public CatRenderer()
    {
        try
        {
            foreach (CatPose pose in Enum.GetValues<CatPose>())
            {
                string resource = ResourcePrefix + pose.ToString().ToLowerInvariant() + ".png";
                using Stream stream = typeof(CatRenderer).Assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException($"Не найден ресурс {resource}.");
                using Image image = Image.FromStream(stream);
                images.Add(pose, new Bitmap(image));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Coordinates of the nose in the original shared canvas, in pixels.</summary>
    public static PointF Nose(CatPose pose) => pose switch
    {
        CatPose.Idle or CatPose.Blink => new PointF(955, 485),
        CatPose.Alert => new PointF(1042, 728),
        CatPose.Lean => new PointF(1097, 1009),
        CatPose.Eat => new PointF(1160, 1337),
        CatPose.Chew => new PointF(1170, 1300),
        CatPose.Rest => new PointF(917, 930),
        _ => throw new ArgumentOutOfRangeException(nameof(pose))
    };

    public void Draw(Graphics graphics, RectangleF canvas, CatPose pose)
    {
        if (canvas.Width <= 0 || canvas.Height <= 0)
            return;

        Bitmap image = images[pose];
        GraphicsState state = graphics.Save();
        try
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(image, canvas,
                new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel);
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    public void Dispose()
    {
        foreach (Bitmap image in images.Values)
            image.Dispose();
        images.Clear();
    }
}
