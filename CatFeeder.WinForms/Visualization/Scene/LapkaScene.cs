using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using CatFeeder.Core.Models;
using CatFeeder.WinForms.Visualization.Cat;

namespace CatFeeder.WinForms.Visualization;

/// <summary>Animated, read-only room panorama driven by the live feeder snapshot.</summary>
public sealed class LapkaScene : Control
{
    private const float SceneHeight = 390;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly SceneAssets assets = new();
    private readonly CatRenderer cat = new();
    private readonly CatAnimator animator = new();
    private readonly Random random = new(42017);
    private readonly List<Particle> particles = new();
    private Feeder? feeder;
    private Guid? feederId;
    private decimal lastHopper, lastBowl;
    private bool hasSnapshot, paused, animate = true;
    private double lastTime, eatingRemaining, burstRemaining, augerPulse;
    private float bowlGrams, hopperRatio;
    private Bitmap? backdrop;
    private (Size Size, bool Auger, float Level, bool Overlay) cacheKey;
    public bool HasOverlay { get; set; }
    public bool IsEating => eatingRemaining > 0 && !IsDispensing;
    public bool IsDispensing => burstRemaining > 0 || feeder?.ActiveFeeding is not null;
    private static readonly RectangleF Dish = new(1008, 283, 188, 125);
    private static readonly RectangleF Rim = new(1036, 311, 132, 23);
    private static readonly RectangleF Tank = new(1162, 88, 156, 100);
    private CatPose currentPose = CatPose.Idle;

    public LapkaScene()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(252, 249, 243);
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Кот и кормушка";
        timer.Tick += Tick;
        lastTime = clock.Elapsed.TotalSeconds;
    }

    /// <summary>Supply a fresh snapshot after model changes. The scene never modifies model state.</summary>
    public void SetState(Feeder? feeder, bool paused, bool animate)
    {
        if (feederId != feeder?.Id)
        {
            Reset();
            feederId = feeder?.Id;
            hasSnapshot = false;
        }
        this.feeder = feeder;
        this.paused = paused;
        this.animate = animate;
        if (!animate) { animator.Reset(); currentPose = CatPose.Idle; eatingRemaining = burstRemaining = 0; particles.Clear(); }
        if (feeder is not null)
        {
            if (hasSnapshot && Visible && !paused && animate)
            {
                decimal hopperDrop = Math.Max(0m, lastHopper - feeder.HopperGrams);
                decimal bowlDrop = Math.Max(0m, lastBowl - feeder.BowlGrams);
                decimal bowlRise = Math.Max(0m, feeder.BowlGrams - lastBowl);
                // Portioners complete inside the command, between UI timer ticks.
                if (hopperDrop > 0.0001m)
                    Emit(hopperDrop, feeder.Type == FeederType.Auger);
                // The actual cat-consumption delta is the only eating trigger.
                if (bowlDrop > 0.0001m && hopperDrop <= 0.0001m)
                    eatingRemaining = Math.Clamp((double)bowlDrop, 0.95, 1.6);
                if (bowlRise > 0.0001m)
                    eatingRemaining = 0;
            }
            hopperRatio = feeder.CapacityGrams > 0
                ? (float)Math.Clamp(feeder.HopperGrams / feeder.CapacityGrams, 0m, 1m) : 0;
            bowlGrams = (float)feeder.BowlGrams;
            lastHopper = feeder.HopperGrams;
            lastBowl = feeder.BowlGrams;
            hasSnapshot = true;
        }
        else
        {
            hopperRatio = bowlGrams = 0;
            eatingRemaining = 0;
            particles.Clear();
        }
        UpdateTimer();
        Invalidate();
    }

    public void Reset()
    {
        particles.Clear();
        eatingRemaining = burstRemaining = augerPulse = 0;
        animator.Reset();
        currentPose = CatPose.Idle;
        hasSnapshot = false;
        lastTime = clock.Elapsed.TotalSeconds;
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        lastTime = clock.Elapsed.TotalSeconds;
        UpdateTimer();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            Reset();
        }
        else
        {
            hasSnapshot = false;
            lastHopper = feeder?.HopperGrams ?? 0;
            lastBowl = feeder?.BowlGrams ?? 0;
        }
        UpdateTimer();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        timer.Stop();
        base.OnHandleDestroyed(e);
    }

    private void UpdateTimer()
    {
        bool enabled = IsHandleCreated && Visible && animate && !paused && feeder is not null;
        if (enabled)
        {
            if (!timer.Enabled) lastTime = clock.Elapsed.TotalSeconds;
            timer.Start();
        }
        else timer.Stop();
    }

    private void Tick(object? sender, EventArgs e)
    {
        double now = clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - lastTime, 0, 0.12);
        lastTime = now;
        Advance(dt);
    }

    private void Advance(double dt)
    {
        if (paused || !animate) return;
        var previous = currentPose;
        bool moving = particles.Count > 0 || IsDispensing;
        eatingRemaining = Math.Max(0, eatingRemaining - dt);
        burstRemaining = Math.Max(0, burstRemaining - dt);
        augerPulse += dt;
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle p = particles[i]; p.Age += dt;
            if (p.Age >= p.Lifetime + .09) particles.RemoveAt(i); else particles[i] = p;
        }
        currentPose = animator.Update(dt, IsDispensing, IsEating, paused, animate);
        if (moving || previous != currentPose) Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    // One coordinate space for the hopper, the outlet, the rim and the cat's paws.
    private void SceneTransform(Graphics g)
    {
        float available = Width * (HasOverlay ? .57f : .96f);
        float scale = Math.Min(Height / SceneHeight, available / 620f);
        float center = HasOverlay ? Width * .733f : Width * .55f;
        g.TranslateTransform(center - 1080 * scale, Height * .9f - 350 * scale);
        g.ScaleTransform(scale, scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 1 || Height < 1) return;
        var key = (ClientSize, feeder?.Type == FeederType.Auger, hopperRatio, HasOverlay);
        if (backdrop is null || key != cacheKey)
        {
            backdrop?.Dispose();
            backdrop = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            using var bg = Graphics.FromImage(backdrop);
            bg.InterpolationMode = InterpolationMode.HighQualityBicubic;
            DrawRoom(bg);
            SceneTransform(bg);
            using var shade = new SolidBrush(Color.FromArgb(48, 69, 34, 17));
            bg.FillEllipse(shade, 1132, 344, 218, 26);
            bg.FillEllipse(shade, 1020, 369, 168, 18);
            bg.FillEllipse(shade, 837, 311, 220, 29);
            DrawFeeder(bg, key.Item2);
            bg.DrawImage(assets.Bowl, Dish);
            cacheKey = key;
        }

        Graphics g = e.Graphics;
        g.DrawImageUnscaled(backdrop, 0, 0);
        var state = g.Save();
        SceneTransform(g);
        if (key.Item2 && IsDispensing)
        {
            using var signal = new SolidBrush(Color.FromArgb(255, 255, 189, 70));
            g.FillEllipse(signal, 1196 + 30 * (.5f + .5f * (float)Math.Sin(augerPulse * 8)), 215, 8, 8);
        }
        DrawBowlFood(g);
        DrawParticles(g);
        cat.Draw(g, new RectangleF(806, -1, 365, 365), currentPose);

        // Only the part of the near lip below the interior ellipse occludes the muzzle.
        using var front = new GraphicsPath();
        front.AddArc(Rim, 0, 180);
        front.AddLine(Rim.Left, Rim.Top + Rim.Height / 2, Rim.Left, Dish.Bottom);
        front.AddLine(Rim.Right, Dish.Bottom, Rim.Right, Rim.Top + Rim.Height / 2);
        front.CloseFigure();
        g.SetClip(front, CombineMode.Intersect);
        g.DrawImage(assets.Bowl, Dish);
        g.Restore(state);
        base.OnPaint(e);
    }

    private void DrawRoom(Graphics g)
    {
        float scale = Math.Max(Width / 3072f, Height / 1024f);
        float w = 3072 * scale, h = 1024 * scale;
        g.DrawImage(assets.Room, new RectangleF(Width - w, Height - h, w, h));
        if (!HasOverlay) return;
        using var light = new LinearGradientBrush(ClientRectangle, Color.FromArgb(255, 227, 168),
            Color.FromArgb(0, 255, 227, 168), 0f);
        light.Blend = new Blend { Positions = new[] { 0f, .24f, .46f, 1f }, Factors = new[] { .04f, .14f, 1f, 1f } };
        g.FillRectangle(light, ClientRectangle);
    }

    private void DrawFeeder(Graphics g, bool auger)
    {
        g.DrawImage(auger ? assets.Auger : assets.Portioner, new RectangleF(1110, 35, 260, 347));
        if (hopperRatio <= 0) return;
        var saved = g.Save();
        // Interior measured inside both glass rails, excluding lid and base.
        using var glass = LapkaTheme.Rounded(Tank, 7);
        g.SetClip(glass, CombineMode.Intersect);
        float depth = Math.Max(4, Tank.Height * hopperRatio);
        g.SetClip(new RectangleF(Tank.Left, Tank.Bottom - depth, Tank.Width, depth), CombineMode.Intersect);
        for (int row = 0; row < 12; row++)
        for (int col = 0; col < 14; col++)
        {
            int i = row * 14 + col;
            float x = Tank.Left + col * 12 - (row % 2) * 6;
            float y = Tank.Bottom - 3 - row * 9 + (i * 13 % 5) * .55f;
            DrawGrain(g, i, x, y, 15, i * 47);
        }
        using var shine = new SolidBrush(Color.FromArgb(74, Color.White));
        g.FillRectangle(shine, Tank.Left, Tank.Top, Tank.Width, Tank.Height);
        g.FillRectangle(shine, Tank.Left + 10, Tank.Top, 8, Tank.Height);
        g.FillRectangle(shine, Tank.Right - 19, Tank.Top, 12, Tank.Height);
        g.Restore(saved);
    }

    private void DrawBowlFood(Graphics g)
    {
        float landed = bowlGrams;
        foreach (var p in particles)
            if (p.Age < p.Lifetime) landed -= p.Grams;
        if (landed < .001f) return;
        var saved = g.Save();
        using var clip = new GraphicsPath();
        clip.AddEllipse(Rim);
        g.SetClip(clip, CombineMode.Intersect);
        int count = (int)Math.Ceiling(Math.Min(1, landed / 55) * 40);
        for (int i = 0; i < count; i++)
        {
            float x = 1102 + (i * 37 % 117) - (i == 0 ? 0 : 58);
            float y = 323 + (i * 7 % 15) - 6;
            DrawGrain(g, i, x, y, 13, i * 53);
        }
        g.Restore(saved);
    }

    private void Emit(decimal grams, bool continuous)
    {
        int count = Math.Clamp((int)Math.Ceiling(Math.Min(20m, grams)), continuous ? 2 : 5, 18);
        for (int i = 0; i < count && particles.Count < 60; i++)
        {
            // Stagger the stream. Every endpoint lies inside the bowl.
            double delay = (continuous ? .12 : .34) * i / count;
            double flight = .29 + random.NextDouble() * .08;
            particles.Add(new Particle { Age = -delay, Lifetime = flight, Grams = (float)grams / count,
                Landing = random.Next(1086, 1146), Rotation = random.Next(360) });
            burstRemaining = Math.Max(burstRemaining, delay + flight + .08);
        }
    }

    private void DrawParticles(Graphics g)
    {
        foreach (var p in particles)
        {
            if (p.Age < 0) continue;
            float t = (float)Math.Min(1, p.Age / p.Lifetime);
            float bounce = Math.Clamp((float)(p.Age - p.Lifetime) / .09f, 0, 1);
            float x = 1198 + (p.Landing - 1198) * t;
            float y = 284 + 39 * t * t - 10 * t * (1 - t) - 16 * bounce * (1 - bounce);
            DrawGrain(g, p.Rotation, x, y, 11, p.Rotation + 200 * t);
        }
    }

    private void DrawGrain(Graphics g, int index, float x, float y, float width, float angle)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        g.DrawImage(assets.Grains[index % 9], -width / 2, -width * .4f, width, width * .8f);
        g.Restore(state);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Stop(); timer.Dispose(); backdrop?.Dispose(); cat.Dispose(); assets.Dispose(); }
        base.Dispose(disposing);
    }

    private struct Particle
    {
        public float Landing, Grams;
        public double Age, Lifetime;

        public int Rotation;
    }
}

internal sealed class SceneAssets : IDisposable
{
    public Bitmap Room { get; } = Load("room.png");
    public Bitmap Portioner { get; } = Load("feeder.png");
    public Bitmap Auger { get; } = Load("feeder-auger.png");
    public Bitmap Bowl { get; } = Load("bowl.png");
    public Bitmap[] Grains { get; }

    public SceneAssets()
    {
        using var source = Load("kibble.png");
        Grains = new Bitmap[9];
        int cellW = source.Width / 3, cellH = source.Height / 3;
        for (int row = 0; row < 3; row++)
        for (int col = 0; col < 3; col++)
        {
            using var crop = source.Clone(new Rectangle(col * cellW, row * cellH, cellW, cellH), PixelFormat.Format32bppArgb);
            Rectangle bounds = AlphaBounds(crop);
            Grains[row * 3 + col] = crop.Clone(bounds, PixelFormat.Format32bppArgb);
        }
    }

    private static Bitmap Load(string file)
    {
        string resource = typeof(SceneAssets).Assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(".Resources.Lapka.Scene." + file, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Не найден ресурс сцены " + file);
        using Stream stream = typeof(SceneAssets).Assembly.GetManifestResourceStream(resource)!;
        using Image image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    private static Rectangle AlphaBounds(Bitmap bitmap)
    {
        int left = bitmap.Width, top = bitmap.Height, right = -1, bottom = -1;
        for (int y = 0; y < bitmap.Height; y += 2)
        for (int x = 0; x < bitmap.Width; x += 2)
            if (bitmap.GetPixel(x, y).A > 20)
            { left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y); }
        if (right < left || bottom < top) throw new InvalidDataException("Пустая гранула.");
        return Rectangle.FromLTRB(Math.Max(0, left - 3), Math.Max(0, top - 3),
            Math.Min(bitmap.Width, right + 4), Math.Min(bitmap.Height, bottom + 4));
    }

    public void Dispose()
    {
        Room.Dispose(); Portioner.Dispose(); Auger.Dispose(); Bowl.Dispose();
        foreach (Bitmap grain in Grains) grain.Dispose();
    }
}






