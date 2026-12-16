using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.WinForms.Visualization;

namespace CatFeeder.WinForms.Views;

public sealed class FeederWorkspace : MasterWorkspace
{
    private LapkaScene? _scene;
    private Label? _stock, _bowl, _schedule, _mechanism, _status;
    public FeederWorkspace(CatFeederSystem system, User user) : base(system, user, "Устройства владельца", true)
    {
        if (user.Role == UserRole.Owner)
        {
            AddAction("Выдать корм", "feed", true);
            AddAction("Пополнить бак", "replenish");
            AddAction("Метки", "labels");
            AddAction("Назначить расписание", "assign");
        }
        else AddAction("Добавить кормушку", "add-feeder", true);
        RefreshData();
    }
    protected override IReadOnlyList<MasterItem> GetItems() => System.Feeders.GetVisibleFeeders(User).Select(f =>
    {
        var next = System.Schedules.GetNextFeeding(f.Id);
        decimal ratio = f.CapacityGrams > 0 ? Math.Clamp(f.HopperGrams / f.CapacityGrams, 0, 1) : 0;
        string status = f.ActiveFeeding is not null ? "Подача корма" : f.IsHopperEmpty() ? "Бак пуст" : "Ожидание";
        string foot = next is { } n ? $"{ratio:P0} · {status} · {n.Time:dd.MM HH:mm}" : $"{ratio:P0} · {status}";
        return new MasterItem(f.Id, f.Name, DisplayNames.FeederTypeName(f.Type), foot, decimal.Round(ratio, 2));
    }).ToList();
    protected override void RenderDetail(Guid? id)
    {
        _scene = null; _stock = _bowl = _schedule = _mechanism = _status = null;
        if (id is null) { Detail.Controls.Add(new BrandEmptyView("Кормушек пока нет", "Добавьте устройство, чтобы видеть его состояние." ) { Width = Math.Max(180, Detail.ClientSize.Width - 24), Height = 300 }); return; }
        var f = System.Feeders.GetVisibleFeeder(User, id.Value);
        WorkspaceStyle.AddLine(Detail, f.Name, 20, 42, true);
        _status = AddValue();
        _scene = new LapkaScene { Height = 220, Width = Math.Max(180, Detail.ClientSize.Width - 24), BackColor = LapkaTheme.Surface, Margin = new Padding(0, 6, 0, 12) };
        Detail.Controls.Add(_scene);
        WorkspaceStyle.AddLine(Detail, "Состояние устройства", 14, 36, true);
        _stock = AddValue(); _bowl = AddValue(); _schedule = AddValue(); _mechanism = AddValue();
        UpdateDetail(id);
    }
    private Label AddValue()
    {
        var l = WorkspaceStyle.Label("", 11, false);
        l.Width = Math.Max(120, Detail.ClientSize.Width - 24); l.Height = 30;
        Detail.Controls.Add(l); return l;
    }
    protected override void UpdateDetail(Guid? id)
    {
        if (id is null || _scene is null) return;
        var f = System.State.Feeders.FirstOrDefault(x => x.Id == id.Value);
        if (f is null) return;
        _scene.SetState(f, System.State.SimulationPaused, InterfaceSettings.Current.AnimationsEnabled && !InterfaceSettings.Current.ReduceMotion);
        _status!.Text = f.ActiveFeeding is not null ? "●  Подача корма" : f.IsHopperEmpty() ? "●  Бак пуст" : "●  Ожидание";
        _status.ForeColor = f.IsHopperEmpty() ? LapkaTheme.Warm : LapkaTheme.Accent;
        _stock!.Text = $"В баке   {f.HopperGrams:0.#} / {f.CapacityGrams:0.#} г";
        _bowl!.Text = $"В миске   {f.BowlGrams:0.#} г";
        _schedule!.Text = $"Расписание   {System.Schedules.GetAssignedScheduleName(f.Id) ?? "не назначено"}";
        _mechanism!.Text = f.Type == FeederType.Portioner ? $"Механизм   порция {f.PortionGrams:0.###} г" : $"Механизм   шнек {f.AugerRateGramsPerSecond:0.###} г/с";
    }
}


