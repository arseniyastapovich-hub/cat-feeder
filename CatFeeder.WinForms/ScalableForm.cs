namespace CatFeeder.WinForms;

public class ScalableForm : Form
{
    protected ScalableForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Icon = LapkaTheme.ApplicationIcon;
    }

    protected override void OnLoad(EventArgs e)
    {
        // Размеры программно созданных форм заданы в единицах 96 DPI.
        // Устанавливаем базу после создания всех дочерних элементов.
        AutoScaleDimensions = new SizeF(96, 96);
        PerformAutoScale();
        base.OnLoad(e);
        var area = Screen.FromControl(this).WorkingArea;
        if (Width <= area.Width && Height <= area.Height) return;

        // На небольшом экране оставляем доступ к содержимому окна прокруткой.
        var contentSize = ClientSize;
        MinimumSize = Size.Empty;
        AutoScroll = true;
        AutoScrollMinSize = contentSize;
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        Location = new Point(
            area.Left + (area.Width - Width) / 2,
            area.Top + (area.Height - Height) / 2);
    }
}
