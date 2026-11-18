using Godot;
using StayBehind.Core;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath CommandControllerPath { get; set; } = new("../CommandController");

    [Export]
    public NodePath QrfCountdownBannerPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner");

    [Export]
    public NodePath QrfCountdownHeaderLabelPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner/MarginContainer/BannerContent/QrfCountdownHeaderLabel");

    [Export]
    public NodePath QrfCountdownTimerLabelPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner/MarginContainer/BannerContent/QrfCountdownTimerLabel");

    [Export]
    public NodePath QrfCountdownBarPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner/MarginContainer/BannerContent/QrfCountdownBar");

    [Export]
    public NodePath PauseBannerPath { get; set; } = new("TopCenter/BannerStack/PauseBanner");

    [Export]
    public NodePath PatrolRoutedBannerPath { get; set; } = new("TopCenter/BannerStack/PatrolRoutedBanner");

    [Export]
    public NodePath SquadWipedBannerPath { get; set; } = new("TopCenter/BannerStack/SquadWipedBanner");

    [Export]
    public NodePath MissionCompleteBannerPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner");

    [Export]
    public NodePath MissionCompleteLabelPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner/MarginContainer/BannerContent/MissionCompleteLabel");

    [Export]
    public NodePath ExtractionSummaryLabelPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner/MarginContainer/BannerContent/ExtractionSummaryLabel");

    [Export]
    public NodePath ReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner/MarginContainer/BannerContent/ReturnToHideoutButton");

    [Export]
    public NodePath SquadRetreatedBannerPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner");

    [Export]
    public NodePath SquadRetreatedLabelPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner/MarginContainer/BannerContent/SquadRetreatedLabel");

    [Export]
    public NodePath RetreatSummaryLabelPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner/MarginContainer/BannerContent/RetreatSummaryLabel");

    [Export]
    public NodePath RetreatReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner/MarginContainer/BannerContent/RetreatReturnToHideoutButton");

    [Export]
    public NodePath SquadScatteredBannerPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner");

    [Export]
    public NodePath SquadScatteredLabelPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner/MarginContainer/BannerContent/SquadScatteredLabel");

    [Export]
    public NodePath ScatterSummaryLabelPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner/MarginContainer/BannerContent/ScatterSummaryLabel");

    [Export]
    public NodePath ScatterReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner/MarginContainer/BannerContent/ScatterReturnToHideoutButton");

    [Export]
    public NodePath DefeatReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/SquadWipedBanner/MarginContainer/BannerContent/DefeatReturnToHideoutButton");

    [Export]
    public NodePath BergenStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/BergenStatusLabel");

    [Export]
    public NodePath FirstAidLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/FirstAidLabel");

    [Export]
    public NodePath StashLootLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/StashLootLabel");

    [Export]
    public NodePath DroneStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/DroneStatusLabel");

    [Export]
    public NodePath DroneTelemetryLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/DroneTelemetryLabel");

    [Export]
    public NodePath WeatherStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/WeatherStatusLabel");

    [Export]
    public NodePath PatrolStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/PatrolStatusLabel");

    [Export]
    public NodePath QrfStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/QrfStatusLabel");

    [Export]
    public NodePath RelayObjectiveLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RelayObjectiveLabel");

    [Export]
    public NodePath RoeStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeStatusLabel");

    [Export]
    public NodePath RoeHoldButtonPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeButtonBar/RoeHoldButton");

    [Export]
    public NodePath RoeTightButtonPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeButtonBar/RoeTightButton");

    [Export]
    public NodePath RoeFreeButtonPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeButtonBar/RoeFreeButton");

    [Export]
    public NodePath RosterStackPath { get; set; } = new("TopRight/SquadRosterPanel/MarginContainer/RosterStack");

    [Export]
    public NodePath ControlLegendLabelPath { get; set; } = new("BottomRight/ControlLegendPanel/MarginContainer/ControlLegendLabel");

    [Export]
    public NodePath SelectedSoldierCardPath { get; set; } = new("BottomLeft/SelectedSoldierCard");

    [Export]
    public NodePath SelectedNameLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedNameLabel");

    [Export]
    public NodePath SelectedStanceLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedStanceLabel");

    [Export]
    public NodePath SelectedHpLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedHpLabel");

    [Export]
    public NodePath SelectedStaminaLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedStaminaLabel");

    [Export]
    public NodePath SelectedStaminaBarPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedStaminaBar");

    [Export]
    public NodePath SelectedAccuracyLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedAccuracyLabel");

    [Export]
    public NodePath SelectedBergenLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedBergenLabel");

    [Export]
    public NodePath SelectedAmmoLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedAmmoLabel");

    [Export]
    public NodePath SelectedFirstAidLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedFirstAidLabel");

    [Export]
    public NodePath SelectedPocketLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedPocketLabel");

    [Export]
    public NodePath SelectedBergenLootLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedBergenLootLabel");

    [Export]
    public NodePath SelectedSearchLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedSearchLabel");

    [Export]
    public NodePath SelectedSearchBarPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedSearchBar");

    public bool IsQrfCountdownBannerVisible => _qrfCountdownBanner != null && _qrfCountdownBanner.Visible;
    public string QrfCountdownHeaderText => _qrfCountdownHeaderLabel != null ? _qrfCountdownHeaderLabel.Text : "";
    public string QrfCountdownTimerText => _qrfCountdownTimerLabel != null ? _qrfCountdownTimerLabel.Text : "";
    public double QrfCountdownProgressValue => _qrfCountdownBar != null ? _qrfCountdownBar.Value : 0.0;
    public bool IsPauseBannerVisible => _pauseBanner != null && _pauseBanner.Visible;
    public bool IsPatrolRoutedBannerVisible => _patrolRoutedBanner != null && _patrolRoutedBanner.Visible;
    public bool IsSquadWipedBannerVisible => _squadWipedBanner != null && _squadWipedBanner.Visible;
    public bool IsMissionCompleteBannerVisible => _missionCompleteBanner != null && _missionCompleteBanner.Visible;
    public bool IsSquadRetreatedBannerVisible => _squadRetreatedBanner != null && _squadRetreatedBanner.Visible;
    public bool IsSquadScatteredBannerVisible => _squadScatteredBanner != null && _squadScatteredBanner.Visible;
    public bool IsReturnToHideoutVisible =>
        (_returnToHideoutButton != null && _returnToHideoutButton.Visible) ||
        (_retreatReturnToHideoutButton != null && _retreatReturnToHideoutButton.Visible) ||
        (_scatterReturnToHideoutButton != null && _scatterReturnToHideoutButton.Visible) ||
        (_defeatReturnToHideoutButton != null && _defeatReturnToHideoutButton.Visible);
    public string MissionCompleteText => _missionCompleteLabel != null ? _missionCompleteLabel.Text : "";
    public string ExtractionSummaryText => _extractionSummaryLabel != null ? _extractionSummaryLabel.Text : "";
    public string SquadRetreatedText => _squadRetreatedLabel != null ? _squadRetreatedLabel.Text : "";
    public string RetreatSummaryText => _retreatSummaryLabel != null ? _retreatSummaryLabel.Text : "";
    public string SquadScatteredText => _squadScatteredLabel != null ? _squadScatteredLabel.Text : "";
    public string ScatterSummaryText => _scatterSummaryLabel != null ? _scatterSummaryLabel.Text : "";
    public bool IsSelectedCardVisible => _selectedSoldierCard != null && _selectedSoldierCard.Visible;
    public string BergenStatusText => _bergenStatusLabel != null ? _bergenStatusLabel.Text : "";
    public string FirstAidText => _firstAidLabel != null ? _firstAidLabel.Text : "";
    public string DroneStatusText => _droneStatusLabel != null ? _droneStatusLabel.Text : "";
    public string DroneTelemetryText => _droneTelemetryLabel != null ? _droneTelemetryLabel.Text : "";
    public string WeatherStatusText => _weatherStatusLabel != null ? _weatherStatusLabel.Text : "";
    public string PatrolStatusText => _patrolStatusLabel != null ? _patrolStatusLabel.Text : "";
    public string QrfStatusText => _qrfStatusLabel != null ? _qrfStatusLabel.Text : "";
    public string RelayObjectiveText => _relayObjectiveLabel != null ? _relayObjectiveLabel.Text : "";
    public string RoeStatusText => _roeStatusLabel != null ? _roeStatusLabel.Text : "";
    public SquadRoe ActiveHighlightedRoe => _activeHighlightedRoe;
    public string ControlLegendText => _controlLegendLabel != null ? _controlLegendLabel.Text : "";
    public string SquadRosterText
    {
        get
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _squadRosterRows.Length; i++)
            {
                if (_squadRosterRows[i] != null && _squadRosterRows[i].Visible)
                {
                    if (sb.Length > 0)
                    {
                        sb.Append('\n');
                    }
                    sb.Append(_squadRosterRows[i].Text);
                }
            }

            return sb.ToString();
        }
    }

    public string GetSquadRosterRowText(int index)
    {
        if (index < 0 || index >= _squadRosterRows.Length || _squadRosterRows[index] == null)
        {
            return "";
        }

        return _squadRosterRows[index].Text;
    }

    public string SelectedSoldierNameText => _selectedNameLabel != null ? _selectedNameLabel.Text : "";
    public string SelectedStanceText => _selectedStanceLabel != null ? _selectedStanceLabel.Text : "";
    public string SelectedHpText => _selectedHpLabel != null ? _selectedHpLabel.Text : "";
    public string SelectedStaminaText => _selectedStaminaLabel != null ? _selectedStaminaLabel.Text : "";
    public string SelectedAccuracyText => _selectedAccuracyLabel != null ? _selectedAccuracyLabel.Text : "";
    public string SelectedBergenText => _selectedBergenLabel != null ? _selectedBergenLabel.Text : "";
    public string SelectedAmmoText => _selectedAmmoLabel != null ? _selectedAmmoLabel.Text : "";
    public string SelectedFirstAidText => _selectedFirstAidLabel != null ? _selectedFirstAidLabel.Text : "";
    public string StashLootText => _stashLootLabel != null ? _stashLootLabel.Text : "";
    public string SelectedPocketText => _selectedPocketLabel != null ? _selectedPocketLabel.Text : "";
    public string SelectedBergenLootText => _selectedBergenLootLabel != null ? _selectedBergenLootLabel.Text : "";
    public string SelectedSearchText => _selectedSearchLabel != null ? _selectedSearchLabel.Text : "";
    public bool IsSelectedSearchVisible => _selectedSearchBar != null && _selectedSearchBar.Visible;
    public double SelectedSearchProgressValue => _selectedSearchBar != null ? _selectedSearchBar.Value : 0.0;
    public double SelectedStaminaValue => _selectedStaminaBar != null ? _selectedStaminaBar.Value : 0.0;
    public double SelectedStaminaMax => _selectedStaminaBar != null ? _selectedStaminaBar.MaxValue : 0.0;
}
