using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    public readonly struct GroupSelectionCardState
    {
        public GroupSelectionCardState(
            bool isVisible,
            bool isKitBarVisible,
            string headerText,
            string stanceText,
            string hpText,
            string staminaText,
            float avgStamina,
            float avgMaxStamina,
            string accuracyText,
            string bergenText,
            string ammoText,
            string firstAidText,
            string pocketText,
            string bergenLootText)
        {
            IsVisible = isVisible;
            IsKitBarVisible = isKitBarVisible;
            HeaderText = headerText ?? "";
            StanceText = stanceText ?? "";
            HpText = hpText ?? "";
            StaminaText = staminaText ?? "";
            AvgStamina = avgStamina;
            AvgMaxStamina = avgMaxStamina;
            AccuracyText = accuracyText ?? "";
            BergenText = bergenText ?? "";
            AmmoText = ammoText ?? "";
            FirstAidText = firstAidText ?? "";
            PocketText = pocketText ?? "";
            BergenLootText = bergenLootText ?? "";
        }

        public bool IsVisible { get; }
        public bool IsKitBarVisible { get; }
        public string HeaderText { get; }
        public string StanceText { get; }
        public string HpText { get; }
        public string StaminaText { get; }
        public float AvgStamina { get; }
        public float AvgMaxStamina { get; }
        public string AccuracyText { get; }
        public string BergenText { get; }
        public string AmmoText { get; }
        public string FirstAidText { get; }
        public string PocketText { get; }
        public string BergenLootText { get; }
    }

    [Export]
    public NodePath SelectAllSquadButtonPath { get; set; } =
        new("TopRight/SquadRosterPanel/MarginContainer/RosterStack/RosterHeaderRow/SelectAllSquadButton");

    private Button _selectAllSquadButton;
    private readonly List<string> _selectedSoldierIds = new();

    public IReadOnlyList<string> SelectedSoldierIds => _selectedSoldierIds;

    public static bool IsRosterSoldierSelected(IReadOnlyList<string> selectedSoldierIds, string soldierId)
    {
        if (selectedSoldierIds == null || string.IsNullOrEmpty(soldierId))
        {
            return false;
        }

        for (int i = 0; i < selectedSoldierIds.Count; i++)
        {
            if (string.Equals(selectedSoldierIds[i], soldierId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static GroupSelectionCardState BuildGroupSelectionCardState(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> selectedSoldierIds)
    {
        if (snapshot?.Soldiers == null || selectedSoldierIds == null || selectedSoldierIds.Count < 2)
        {
            return default;
        }

        var living = new List<SoldierSnapshotDto>(selectedSoldierIds.Count);
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp > 0 && IsRosterSoldierSelected(selectedSoldierIds, s.Id))
            {
                living.Add(s);
            }
        }

        if (living.Count < 2)
        {
            return default;
        }

        int totalHp = 0;
        int totalCap = 0;
        int totalRounds = 0;
        float sumStam = 0.0f;
        float sumMaxStam = 0.0f;
        bool anySprinting = false;
        bool anyPinned = false;
        float maxSuppression = 0.0f;
        var firstStance = living[0].Stance;
        bool uniformStance = true;

        for (int i = 0; i < living.Count; i++)
        {
            var s = living[i];
            totalHp += s.Hp;
            totalCap += s.RevivedCap;
            totalRounds += Math.Max(0, s.AmmoRounds);
            sumStam += s.Stamina;
            sumMaxStam += s.MaxStamina;
            if (s.IsSprinting) anySprinting = true;
            if (s.IsPinned) anyPinned = true;
            if (s.Suppression > maxSuppression) maxSuppression = s.Suppression;
            if (s.Stance != firstStance) uniformStance = false;
        }

        float inv = 1.0f / living.Count;
        float avgStam = sumStam * inv;
        float avgMaxStam = Math.Max(1.0f, sumMaxStam * inv);
        string sprintTag = anySprinting ? " [SPRINT]" : "";
        string suppTag = FormatSuppressionTag(maxSuppression, anyPinned);
        string header = $"SQUAD SELECTED: {living.Count} OPERATORS{sprintTag}{suppTag}";
        string stanceText = uniformStance ? FormatSoldierStanceLabel(firstStance) : "STANCE: MIXED";
        string hpText = $"HP TOTAL: {totalHp}/{totalCap} ({living.Count} ACTIVE)";
        string staminaText = $"AVG STAMINA: {avgStam:F0} / {avgMaxStam:F0}";
        string accuracyText = "ORDERS: RMB GROUP MOVE / FOCUS FIRE";
        string bergenText = FormatSelectedBergenStatusText(snapshot.HasBergenCache, snapshot.Outcome);
        string ammoText = $"PRIMARY AMMO POOL: {totalRounds} RDS";
        string firstAidText = $"FIRST AID: {Math.Max(0, snapshot.FirstAidKits)} | KIT: CLICK 1 SOLDIER";
        string pocketText = "KIT BAR HIDDEN [GROUP SELECTION]";
        string bergenLootText = "SHIFT+LMB TOGGLE | ESC CLEAR";

        return new GroupSelectionCardState(
            isVisible: true,
            isKitBarVisible: false,
            headerText: header,
            stanceText: stanceText,
            hpText: hpText,
            staminaText: staminaText,
            avgStamina: avgStam,
            avgMaxStamina: avgMaxStam,
            accuracyText: accuracyText,
            bergenText: bergenText,
            ammoText: ammoText,
            firstAidText: firstAidText,
            pocketText: pocketText,
            bergenLootText: bergenLootText);
    }

    private void BindGroupSelectionNodes()
    {
        _selectAllSquadButton = GetNodeOrNull<Button>(SelectAllSquadButtonPath);
        if (_selectAllSquadButton != null)
        {
            _selectAllSquadButton.Pressed += OnSelectAllSquadButtonPressed;
        }
    }

    private void UnbindGroupSelectionNodes()
    {
        if (_selectAllSquadButton != null)
        {
            _selectAllSquadButton.Pressed -= OnSelectAllSquadButtonPressed;
        }
    }

    private void OnSelectAllSquadButtonPressed()
    {
        _commandController?.SelectAllLivingSoldiers();
    }

    private void SyncSelectedSoldiersFromController(string fallbackActorId)
    {
        _selectedSoldierIds.Clear();
        if (_commandController != null)
        {
            var ids = _commandController.SelectedSoldierIds;
            if (ids != null)
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    if (!string.IsNullOrEmpty(ids[i]))
                    {
                        _selectedSoldierIds.Add(ids[i]);
                    }
                }
            }

            _selectedSoldierId = _commandController.SelectedSoldierId;
            return;
        }

        if (!string.IsNullOrEmpty(fallbackActorId))
        {
            _selectedSoldierIds.Add(fallbackActorId);
            _selectedSoldierId = fallbackActorId;
        }
        else
        {
            _selectedSoldierId = null;
        }
    }

    private void UpdateSelectAllSquadButtonHighlight(SimulationSnapshotDto snapshot)
    {
        if (_selectAllSquadButton == null)
        {
            return;
        }

        int livingCount = 0;
        int selectedLivingCount = 0;
        if (snapshot?.Soldiers != null)
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                var s = snapshot.Soldiers[i];
                if (s.Hp > 0)
                {
                    livingCount++;
                    if (IsRosterSoldierSelected(_selectedSoldierIds, s.Id) ||
                        (!string.IsNullOrEmpty(_selectedSoldierId) && s.Id == _selectedSoldierId))
                    {
                        selectedLivingCount++;
                    }
                }
            }
        }

        bool allSelected = livingCount > 0 && selectedLivingCount == livingCount;
        ApplyRoeButtonHighlight(_selectAllSquadButton, allSelected);
        _selectAllSquadButton.Disabled = livingCount == 0;
    }

    private bool TryApplyGroupSelectedSoldierCard(SimulationSnapshotDto snapshot)
    {
        var groupState = BuildGroupSelectionCardState(snapshot, _selectedSoldierIds);
        if (!groupState.IsVisible)
        {
            return false;
        }

        _selectedSoldierCard.Visible = true;
        UpdateSelectedKitBar(null);
        if (_selectedNameLabel != null) _selectedNameLabel.Text = groupState.HeaderText;
        if (_selectedStanceLabel != null) _selectedStanceLabel.Text = groupState.StanceText;
        if (_selectedHpLabel != null) _selectedHpLabel.Text = groupState.HpText;
        if (_selectedStaminaLabel != null) _selectedStaminaLabel.Text = groupState.StaminaText;
        if (_selectedStaminaBar != null)
        {
            _selectedStaminaBar.MaxValue = groupState.AvgMaxStamina;
            _selectedStaminaBar.Value = Mathf.Clamp(groupState.AvgStamina, 0.0f, groupState.AvgMaxStamina);
        }

        if (_selectedAccuracyLabel != null) _selectedAccuracyLabel.Text = groupState.AccuracyText;
        if (_selectedBergenLabel != null) _selectedBergenLabel.Text = groupState.BergenText;
        if (_selectedAmmoLabel != null) _selectedAmmoLabel.Text = groupState.AmmoText;
        if (_selectedFirstAidLabel != null) _selectedFirstAidLabel.Text = groupState.FirstAidText;
        if (_selectedPocketLabel != null) _selectedPocketLabel.Text = groupState.PocketText;
        if (_selectedBergenLootLabel != null) _selectedBergenLootLabel.Text = groupState.BergenLootText;
        if (_selectedSearchLabel != null)
        {
            _selectedSearchLabel.Visible = false;
            _selectedSearchLabel.Text = "";
        }

        if (_selectedSearchBar != null)
        {
            _selectedSearchBar.Visible = false;
            _selectedSearchBar.Value = 0.0;
        }

        return true;
    }
}
