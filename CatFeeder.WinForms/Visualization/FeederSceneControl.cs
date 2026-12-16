using System.Diagnostics;
using CatFeeder.Core.Models;

namespace CatFeeder.WinForms.Visualization;

public enum ScenePresentation { Standard, Hero, Login }

/// <summary>A read-only, animated view of a feeder and its cat.</summary>
public sealed class FeederSceneControl : Control
{
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastTick;
    private double _ambientTime;
    private double _mechanismTime;
    private double _approach;
    private double _attention;
    private double _lastMotionTime;
    private ScenePresentation _presentation;
    private SceneState _state;
    private Bitmap? _staticLayer;
    private SceneState _staticState;
    private Size _staticSize;
    private bool _staticCompact;
    private ScenePresentation _staticPresentation;

    public ScenePresentation Presentation
    {
        get => _presentation;
        set
        {
            if (_presentation == value) return;
            _presentation = value;
            _staticLayer?.Dispose();
            _staticLayer = null;
            UpdateTimer();
            Invalidate();
        }
    }

    public FeederSceneControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = LapkaTheme.Background;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Сцена кормушки";
        _timer = new System.Windows.Forms.Timer { Interval = 33 };
        _timer.Tick += OnAnimationTick;
        _lastTick = _clock.Elapsed.TotalSeconds;
    }

    /// <summary>Copies the displayed values. Call on the UI thread after simulation updates.</summary>
    public void SetState(Feeder? feeder, bool paused)
    {
        var next = feeder is null
            ? default
            : new SceneState(true, feeder.Type,
                feeder.CapacityGrams > 0 ? (double)Math.Clamp(feeder.HopperGrams / feeder.CapacityGrams, 0m, 1m) : 0,
                (double)Math.Max(0m, feeder.BowlGrams),
                feeder.ActiveFeeding is not null && feeder.HopperGrams > 0,
                paused);
        if (_state == next) { UpdateTimer(); return; }
        if (next.Dispensing && !_state.Dispensing) _attention = 0.65;
        _state = next;
        AccessibleDescription = !next.HasFeeder ? "Кормушка не выбрана."
            : next.Paused ? "Симуляция приостановлена."
            : next.Dispensing ? "Идёт подача корма."
            : next.BowlGrams > 0 ? "Кот ест из миски." : "Кормушка ожидает подачи.";
        UpdateTimer();
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _lastTick = _clock.Elapsed.TotalSeconds;
        UpdateTimer();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (_timer is not null) UpdateTimer();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        _timer.Stop();
        base.OnHandleDestroyed(e);
    }

    private void UpdateTimer()
    {
        if (!InterfaceSettings.Current.AnimationsEnabled || InterfaceSettings.Current.ReduceMotion)
        {
            _approach = _state.Dispensing || _state.BowlGrams > 0 ? 1 : 0;
            _attention = 0;
            _timer.Stop();
            Invalidate();
            return;
        }
        if (!IsHandleCreated || !Visible || (_presentation != ScenePresentation.Login && !_state.HasFeeder) || _state.Paused)
        {
            _timer.Stop();
            return;
        }
        int interval = 33;
        if (_timer.Enabled && _timer.Interval == interval) return;
        _timer.Interval = interval;
        _lastTick = _clock.Elapsed.TotalSeconds;
        _timer.Start();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (!InterfaceSettings.Current.AnimationsEnabled || InterfaceSettings.Current.ReduceMotion)
        {
            UpdateTimer();
            return;
        }
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _lastTick, 0, 0.15);
        _lastTick = now;
        _ambientTime += dt;
        if (_state.Dispensing) _mechanismTime += dt;
        _attention = Math.Max(0, _attention - dt);
        double target = _state.Dispensing || _state.BowlGrams > 0 ? 1 : 0;
        _approach = Math.Clamp(_approach + Math.Clamp(target - _approach, -dt * 0.85, dt * 0.85), 0, 1);
        if (_approach > 0 && _approach < 1) _lastMotionTime += dt;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ClientSize.Width < 2 || ClientSize.Height < 2) return;
        var g = e.Graphics;
        float dpi = DeviceDpi / 96f;
        var padding = 6f * dpi;
        // Very small controls need a separate caption row to keep it clear of the hopper.
        bool captionRow = _presentation == ScenePresentation.Standard && (ClientSize.Width < 220 * dpi || ClientSize.Height < 95 * dpi);
        float captionHeight = captionRow && ClientSize.Height >= 55 * dpi ? 25 * dpi : 0;
        var viewport = _presentation == ScenePresentation.Login ? new RectangleF(0, 0, ScenePainter.LoginWidth, ScenePainter.LoginHeight)
            : _presentation == ScenePresentation.Hero ? new RectangleF(75, 12, 680, 300) : new RectangleF(0, 0, ScenePainter.Width, ScenePainter.Height);
        float canvasWidth = _presentation == ScenePresentation.Login ? ScenePainter.LoginWidth : ScenePainter.Width;
        float canvasHeight = _presentation == ScenePresentation.Login ? ScenePainter.LoginHeight : ScenePainter.Height;
        var scale = Math.Min((ClientSize.Width - padding * 2) / viewport.Width,
            (ClientSize.Height - captionHeight - padding * 2) / viewport.Height);
        if (scale <= 0) return;
        bool compact = _presentation != ScenePresentation.Standard || scale < 0.65f * DeviceDpi / 96f;
        var state = g.Save();
        try
        {
            g.TranslateTransform((ClientSize.Width - viewport.Width * scale) / 2,
                captionHeight + (ClientSize.Height - captionHeight - viewport.Height * scale) / 2);
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-viewport.X, -viewport.Y);
            var layerSize = new Size(Math.Max(1, (int)Math.Ceiling(canvasWidth * scale)),
                Math.Max(1, (int)Math.Ceiling(canvasHeight * scale)));
            // Quantize only the static artwork to visible grain counts.
            var visualState = _state with
            {
                HopperFraction = Math.Round(_state.HopperFraction * 100) / 100,
                BowlGrams = _state.BowlGrams <= 0 ? 0 :
                    Math.Max(3, Math.Ceiling(Math.Min(36, _state.BowlGrams * 1.7))) / 1.7 - 0.00001
            };
            if (_staticLayer is null || _staticSize != layerSize || _staticState != visualState || _staticCompact != compact || _staticPresentation != _presentation)
            {
                _staticLayer?.Dispose();
                _staticLayer = null;
                var layer = new Bitmap(layerSize.Width, layerSize.Height);
                try
                {
                    using var canvas = Graphics.FromImage(layer);
                    canvas.ScaleTransform(layerSize.Width / canvasWidth, layerSize.Height / canvasHeight);
                    ScenePainter.DrawStatic(canvas, visualState, compact, _presentation);
                    _staticLayer = layer;
                    _staticState = visualState;
                    _staticSize = layerSize;
                    _staticCompact = compact;
                    _staticPresentation = _presentation;
                }
                catch
                {
                    layer.Dispose();
                    throw;
                }
            }
            g.DrawImage(_staticLayer, new RectangleF(0, 0, canvasWidth, canvasHeight),
                new RectangleF(0, 0, layerSize.Width, layerSize.Height), GraphicsUnit.Pixel);
            bool still = !InterfaceSettings.Current.AnimationsEnabled || InterfaceSettings.Current.ReduceMotion;
            ScenePainter.DrawMotion(g, _state, still ? 0 : _ambientTime, still ? 0 : _mechanismTime,
                still ? (_state.Dispensing || _state.BowlGrams > 0 ? 1 : 0) : _approach,
                still ? 0 : _attention, still ? 0 : _lastMotionTime, _presentation);
        }
        finally { g.Restore(state); }
        if (compact && _presentation == ScenePresentation.Standard) DrawCompactCaption(g, scale, captionHeight);
    }

    private void DrawCompactCaption(Graphics g, float scale, float captionHeight)
    {
        float dpi = DeviceDpi / 96f;
        if (ClientSize.Width < 110 * dpi || ClientSize.Height < 40 * dpi) return;
        string caption = !_state.HasFeeder ? "Выберите кормушку" : _state.Paused ? "Пауза"
            : _state.Dispensing ? "Подача корма" : _state.BowlGrams > 0 ? "Кот ест" : "Ожидание";
        using var font = new Font("Segoe UI", 11 * dpi, FontStyle.Bold, GraphicsUnit.Pixel);
        if (!_state.HasFeeder)
        {
            TextRenderer.DrawText(g, caption, font, ClientRectangle, Color.FromArgb(102, 112, 133),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            return;
        }
        float sceneRight = (ClientSize.Width + ScenePainter.Width * scale) / 2;
        float sceneTop = captionHeight + (ClientSize.Height - captionHeight - ScenePainter.Height * scale) / 2;
        float width = Math.Min(112 * dpi, captionHeight > 0 ? ClientSize.Width - 12 * dpi : ScenePainter.Width * scale - 8 * dpi);
        float height = 22 * dpi;
        if (width < 65 * dpi || (captionHeight == 0 && ScenePainter.Height * scale < 38 * dpi)) return;
        var bounds = captionHeight > 0
            ? new RectangleF(6 * dpi, 2 * dpi, width, height)
            : new RectangleF(sceneRight - width - 5 * dpi, sceneTop + 4 * dpi, width, height);
        var saved = g.Save();
        try
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var badge = ScenePainter.Round(bounds.X, bounds.Y, bounds.Width, bounds.Height, 11 * dpi);
            using var fill = new SolidBrush(Color.White);
            using var border = new Pen(Color.FromArgb(220, 227, 234), dpi);
            g.FillPath(fill, badge);
            g.DrawPath(border, badge);
            var signal = _state.Paused ? Color.FromArgb(102, 112, 133) : _state.Dispensing
                ? Color.FromArgb(244, 162, 97) : Color.FromArgb(25, 125, 112);
            using var dot = new SolidBrush(signal);
            g.FillEllipse(dot, bounds.X + 7 * dpi, bounds.Y + 8 * dpi, 6 * dpi, 6 * dpi);
            var textBounds = Rectangle.Round(new RectangleF(bounds.X + 17 * dpi, bounds.Y, bounds.Width - 20 * dpi, height));
            TextRenderer.DrawText(g, caption, font, textBounds, Color.FromArgb(29, 41, 57),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        finally { g.Restore(saved); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Tick -= OnAnimationTick;
            _timer.Dispose();
            _staticLayer?.Dispose();
            _staticLayer = null;
        }
        base.Dispose(disposing);
    }
}

internal readonly record struct SceneState(bool HasFeeder, FeederType Type, double HopperFraction,
    double BowlGrams, bool Dispensing, bool Paused);
