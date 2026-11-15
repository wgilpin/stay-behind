using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System;

namespace StayBehind.Presentation;

public sealed class HideoutViewModel
{
    public string DayHeaderText { get; init; } = "DAY 1 / 7";
    public string[] RosterRows { get; init; } = Array.Empty<string>();
    public string FirstAidText { get; init; } = "FIRST AID: 2";
    public string TargetSiteText { get; init; } = "TARGET SITE: Farmstead";
    public string WeatherText { get; init; } = "WEATHER: CLEAR";
    public bool IsDefeatBannerVisible { get; init; }
    public bool CanRestOrLaunch { get; init; } = true;
}

/// <summary>
/// 2D Hideout screen presenter bound to the <see cref="OperationSession"/> autoload.
/// </summary>
public partial class HideoutScreenController : Control
{
    public const string HideoutScenePath = "res://Scenes/Ui/HideoutScreen.tscn";
    public const string FarmsteadScenePath = "res://Scenes/Maps/FarmsteadSlice1.tscn";

    [Export]
    public NodePath DayHeaderLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/HeaderRow/DayHeaderLabel");

    [Export]
    public NodePath WeatherLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/HeaderRow/WeatherLabel");

    [Export]
    public NodePath TargetSiteLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/BriefingRow/TargetSiteLabel");

    [Export]
    public NodePath FirstAidLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/BriefingRow/FirstAidLabel");

    [Export]
    public NodePath RosterListPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/RosterPanel/MarginContainer/RosterList");

    [Export]
    public NodePath RestDayButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/RestDayButton");

    [Export]
    public NodePath LaunchRaidButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/LaunchRaidButton");

    [Export]
    public NodePath OperationFailedBannerPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner");

    [Export]
    public NodePath NewOperationButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner/MarginContainer/BannerStack/NewOperationButton");

    private OperationSession _operationSession;
    private Label _dayHeaderLabel;
    private Label _weatherLabel;
    private Label _targetSiteLabel;
    private Label _firstAidLabel;
    private readonly Label[] _rosterRows = new Label[4];
    private Button _restDayButton;
    private Button _launchRaidButton;
    private Control _operationFailedBanner;
    private Button _newOperationButton;

    public static string FormatDayHeaderText(int day, int maxDays)
    {
        int safeMax = Math.Max(1, maxDays);
        int clampedDay = Math.Clamp(day, 1, safeMax);
        return $"DAY {clampedDay} / {safeMax}";
    }

    public static string FormatRosterRowText(PersistentSoldierSnapshotDto soldier)
    {
        if (soldier.IsDead || soldier.Hp <= 0)
        {
            return $"{soldier.Id} | KIA";
        }

        return $"{soldier.Id} | HP {soldier.Hp}/{soldier.RevivedCap}";
    }

    public static string FormatFirstAidText(int firstAidKits)
    {
        return $"FIRST AID: {Math.Max(0, firstAidKits)}";
    }

    public static string FormatTargetSiteText(string siteName)
    {
        string safeName = string.IsNullOrWhiteSpace(siteName) ? "Farmstead" : siteName;
        return $"TARGET SITE: {safeName}";
    }

    public static string FormatWeatherText(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => "WEATHER: RAIN",
            WeatherCondition.Fog => "WEATHER: FOG",
            WeatherCondition.Snow => "WEATHER: SNOW",
            _ => "WEATHER: CLEAR"
        };
    }

    public static HideoutViewModel BuildViewModel(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return new HideoutViewModel();
        }

        var rows = new string[snapshot.Roster.Length];
        for (int i = 0; i < snapshot.Roster.Length; i++)
        {
            rows[i] = FormatRosterRowText(snapshot.Roster[i]);
        }

        bool isDefeat = snapshot.Outcome == OperationOutcomeKind.Defeat;
        bool isActive = snapshot.Outcome == OperationOutcomeKind.Active;

        return new HideoutViewModel
        {
            DayHeaderText = FormatDayHeaderText(snapshot.Day, snapshot.MaxDays),
            RosterRows = rows,
            FirstAidText = FormatFirstAidText(snapshot.FirstAidKits),
            TargetSiteText = FormatTargetSiteText(snapshot.TargetSiteName),
            WeatherText = FormatWeatherText(snapshot.Weather),
            IsDefeatBannerVisible = isDefeat,
            CanRestOrLaunch = isActive
        };
    }

    public override void _Ready()
    {
        _dayHeaderLabel = GetNodeOrNull<Label>(DayHeaderLabelPath);
        _weatherLabel = GetNodeOrNull<Label>(WeatherLabelPath);
        _targetSiteLabel = GetNodeOrNull<Label>(TargetSiteLabelPath);
        _firstAidLabel = GetNodeOrNull<Label>(FirstAidLabelPath);

        var rosterList = GetNodeOrNull<Node>(RosterListPath);
        for (int i = 0; i < _rosterRows.Length; i++)
        {
            _rosterRows[i] = rosterList?.GetNodeOrNull<Label>($"RosterRow{i}");
        }

        _restDayButton = GetNodeOrNull<Button>(RestDayButtonPath);
        _launchRaidButton = GetNodeOrNull<Button>(LaunchRaidButtonPath);
        _operationFailedBanner = GetNodeOrNull<Control>(OperationFailedBannerPath);
        _newOperationButton = GetNodeOrNull<Button>(NewOperationButtonPath);

        if (_restDayButton != null)
        {
            _restDayButton.Pressed += OnRestDayPressed;
        }

        if (_launchRaidButton != null)
        {
            _launchRaidButton.Pressed += OnLaunchRaidPressed;
        }

        if (_newOperationButton != null)
        {
            _newOperationButton.Pressed += OnNewOperationPressed;
        }

        _operationSession = ResolveOperationSession();
        if (_operationSession != null)
        {
            _operationSession.OperationChanged += OnOperationChanged;
            ApplySnapshot(_operationSession.CurrentSnapshot);
        }
        else
        {
            ApplySnapshot(Interop.ToOperationSnapshot(Interop.CreateNewOperation()));
        }
    }

    public override void _ExitTree()
    {
        if (_operationSession != null)
        {
            _operationSession.OperationChanged -= OnOperationChanged;
        }
    }

    public OperationSnapshotDto RestDayColdAndDark()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.RestDayColdAndDark();
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto StartNewOperation()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.StartNewOperation();
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public void LaunchRaid()
    {
        var session = ResolveOperationSession();
        if (session == null || session.QueueRaid() == null)
        {
            return;
        }

        if (IsInsideTree())
        {
            GetTree().ChangeSceneToFile(FarmsteadScenePath);
        }
    }

    private OperationSession ResolveOperationSession()
    {
        if (_operationSession != null)
        {
            return _operationSession;
        }

        if (IsInsideTree())
        {
            _operationSession = GetNodeOrNull<OperationSession>("/root/OperationSession") ?? OperationSession.Instance;
        }
        else
        {
            _operationSession = OperationSession.Instance;
        }

        return _operationSession;
    }

    private void OnOperationChanged()
    {
        if (_operationSession != null)
        {
            ApplySnapshot(_operationSession.CurrentSnapshot);
        }
    }

    private void OnRestDayPressed()
    {
        RestDayColdAndDark();
    }

    private void OnLaunchRaidPressed()
    {
        LaunchRaid();
    }

    private void OnNewOperationPressed()
    {
        StartNewOperation();
    }

    private void ApplySnapshot(OperationSnapshotDto snapshot)
    {
        var vm = BuildViewModel(snapshot);

        if (_dayHeaderLabel != null)
        {
            _dayHeaderLabel.Text = vm.DayHeaderText;
        }

        if (_weatherLabel != null)
        {
            _weatherLabel.Text = vm.WeatherText;
        }

        if (_targetSiteLabel != null)
        {
            _targetSiteLabel.Text = vm.TargetSiteText;
        }

        if (_firstAidLabel != null)
        {
            _firstAidLabel.Text = vm.FirstAidText;
        }

        for (int i = 0; i < _rosterRows.Length; i++)
        {
            var row = _rosterRows[i];
            if (row == null)
            {
                continue;
            }

            if (i < vm.RosterRows.Length)
            {
                row.Text = vm.RosterRows[i];
                bool isDead = snapshot != null && i < snapshot.Roster.Length && (snapshot.Roster[i].IsDead || snapshot.Roster[i].Hp <= 0);
                row.AddThemeColorOverride(
                    "font_color",
                    isDead ? new Color(0.86f, 0.42f, 0.40f) : new Color(0.88f, 0.92f, 0.85f));
                row.Visible = true;
            }
            else
            {
                row.Visible = false;
            }
        }

        if (_operationFailedBanner != null)
        {
            _operationFailedBanner.Visible = vm.IsDefeatBannerVisible;
        }

        if (_restDayButton != null)
        {
            _restDayButton.Disabled = !vm.CanRestOrLaunch;
        }

        if (_launchRaidButton != null)
        {
            _launchRaidButton.Disabled = !vm.CanRestOrLaunch;
        }
    }
}
