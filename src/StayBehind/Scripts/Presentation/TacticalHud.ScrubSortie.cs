using Godot;
using StayBehind.Core;
using StayBehind.PlayerInput;
using System;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    [Export]
    public NodePath ScrubSortieBannerPath { get; set; } = new("TopCenter/BannerStack/ScrubSortieBanner");

    [Export]
    public NodePath ScrubSortiePromptLabelPath { get; set; } = new("TopCenter/BannerStack/ScrubSortieBanner/MarginContainer/BannerContent/ScrubSortiePromptLabel");

    [Export]
    public NodePath ScrubSortieDetailLabelPath { get; set; } = new("TopCenter/BannerStack/ScrubSortieBanner/MarginContainer/BannerContent/ScrubSortieDetailLabel");

    [Export]
    public NodePath ConfirmScrubSortieButtonPath { get; set; } = new("TopCenter/BannerStack/ScrubSortieBanner/MarginContainer/BannerContent/ScrubSortieButtonRow/ConfirmScrubSortieButton");

    [Export]
    public NodePath CancelScrubSortieButtonPath { get; set; } = new("TopCenter/BannerStack/ScrubSortieBanner/MarginContainer/BannerContent/ScrubSortieButtonRow/CancelScrubSortieButton");

    private Control _scrubSortieBanner;
    private Label _scrubSortiePromptLabel;
    private Label _scrubSortieDetailLabel;
    private Button _confirmScrubSortieButton;
    private Button _cancelScrubSortieButton;
    private StyleBoxFlat _extractionBannerPanelStyle;

    public bool IsScrubSortiePromptVisible => _scrubSortieBanner != null && _scrubSortieBanner.Visible;
    public string ScrubSortiePromptText => _scrubSortiePromptLabel != null ? _scrubSortiePromptLabel.Text : "";
    public string ScrubSortieDetailText => _scrubSortieDetailLabel != null ? _scrubSortieDetailLabel.Text : "";

    public static string FormatExtractionBannerTitleForTier(SortieExtractionTier tier)
    {
        return tier switch
        {
            SortieExtractionTier.SortieScrubbed => "SORTIE SCRUBBED — RETURNED TO HIDEOUT",
            SortieExtractionTier.WithdrawnToHideout => "WITHDRAWN TO HIDEOUT",
            _ => "MISSION COMPLETE — EXTRACTED",
        };
    }

    public static string FormatExtractionBannerTitleText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "MISSION COMPLETE — EXTRACTED";
        }

        return FormatExtractionBannerTitleForTier(snapshot.ExtractionTier);
    }

    public static int CountExtractedHaulUnits(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return 0;
        }

        int total = 0;
        if (snapshot.CachedBergenLoot != null)
        {
            for (int i = 0; i < snapshot.CachedBergenLoot.Length; i++)
            {
                total += Math.Max(0, snapshot.CachedBergenLoot[i].Quantity);
            }
        }

        var extractedIds = snapshot.ExtractedSoldierIds;
        var soldiers = snapshot.Soldiers;
        if (soldiers == null || extractedIds == null || extractedIds.Length == 0)
        {
            return total;
        }

        for (int s = 0; s < soldiers.Length; s++)
        {
            var soldier = soldiers[s];
            if (soldier.Hp <= 0)
            {
                continue;
            }

            bool isExtracted = false;
            for (int e = 0; e < extractedIds.Length; e++)
            {
                if (extractedIds[e] == soldier.Id)
                {
                    isExtracted = true;
                    break;
                }
            }

            if (!isExtracted)
            {
                continue;
            }

            if (soldier.HasPocketItem)
            {
                total += Math.Max(0, soldier.PocketItem.Quantity);
            }

            if (soldier.CarryingBergen && soldier.CarriedBergenLoot != null)
            {
                for (int b = 0; b < soldier.CarriedBergenLoot.Length; b++)
                {
                    total += Math.Max(0, soldier.CarriedBergenLoot[b].Quantity);
                }
            }
        }

        return total;
    }

    private void ApplyExtractionBannerTierStyle(SortieExtractionTier tier)
    {
        if (_missionCompleteLabel != null)
        {
            _missionCompleteLabel.Text = FormatExtractionBannerTitleForTier(tier);
            Color titleColor = tier switch
            {
                SortieExtractionTier.SortieScrubbed => new Color(0.88f, 0.80f, 0.50f, 1.0f),
                SortieExtractionTier.WithdrawnToHideout => new Color(0.78f, 0.88f, 0.82f, 1.0f),
                _ => new Color(0.45f, 0.95f, 0.58f, 1.0f),
            };
            _missionCompleteLabel.AddThemeColorOverride("font_color", titleColor);
        }

        if (_missionCompleteBanner is PanelContainer panel)
        {
            _extractionBannerPanelStyle ??= new StyleBoxFlat
            {
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomRight = 6,
                CornerRadiusBottomLeft = 6,
            };

            switch (tier)
            {
                case SortieExtractionTier.SortieScrubbed:
                    _extractionBannerPanelStyle.BgColor = new Color(0.11f, 0.11f, 0.10f, 0.90f);
                    _extractionBannerPanelStyle.BorderColor = new Color(0.72f, 0.64f, 0.40f, 0.94f);
                    break;
                case SortieExtractionTier.WithdrawnToHideout:
                    _extractionBannerPanelStyle.BgColor = new Color(0.08f, 0.11f, 0.10f, 0.90f);
                    _extractionBannerPanelStyle.BorderColor = new Color(0.48f, 0.64f, 0.54f, 0.94f);
                    break;
                default:
                    _extractionBannerPanelStyle.BgColor = new Color(0.07f, 0.12f, 0.09f, 0.88f);
                    _extractionBannerPanelStyle.BorderColor = new Color(0.38f, 0.88f, 0.52f, 0.95f);
                    break;
            }

            panel.AddThemeStyleboxOverride("panel", _extractionBannerPanelStyle);
        }
    }

    private void BindScrubSortieNodes()
    {
        _scrubSortieBanner = GetNodeOrNull<Control>(ScrubSortieBannerPath);
        _scrubSortiePromptLabel = GetNodeOrNull<Label>(ScrubSortiePromptLabelPath);
        _scrubSortieDetailLabel = GetNodeOrNull<Label>(ScrubSortieDetailLabelPath);
        _confirmScrubSortieButton = GetNodeOrNull<Button>(ConfirmScrubSortieButtonPath);
        _cancelScrubSortieButton = GetNodeOrNull<Button>(CancelScrubSortieButtonPath);

        if (_confirmScrubSortieButton != null)
        {
            _confirmScrubSortieButton.Pressed += OnConfirmScrubSortiePressed;
        }

        if (_cancelScrubSortieButton != null)
        {
            _cancelScrubSortieButton.Pressed += OnCancelScrubSortiePressed;
        }
    }

    private void UnbindScrubSortieNodes()
    {
        if (_confirmScrubSortieButton != null)
        {
            _confirmScrubSortieButton.Pressed -= OnConfirmScrubSortiePressed;
        }

        if (_cancelScrubSortieButton != null)
        {
            _cancelScrubSortieButton.Pressed -= OnCancelScrubSortiePressed;
        }
    }

    private void OnConfirmScrubSortiePressed()
    {
        _commandController?.ConfirmScrubSortie();
    }

    private void OnCancelScrubSortiePressed()
    {
        _commandController?.CancelScrubSortiePrompt();
    }

    private void OnScrubSortiePromptChanged(bool visible)
    {
        UpdateScrubSortieBanner(visible);
    }

    private void UpdateScrubSortieBanner(bool visible)
    {
        UpdateBanner(_scrubSortieBanner, visible);
    }

    private void SyncScrubSortieBannerWithSnapshot(SimulationSnapshotDto snapshot)
    {
        bool show = _commandController != null &&
            _commandController.IsScrubSortiePromptOpen &&
            CommandController.ShouldPromptScrubSortie(snapshot);
        UpdateScrubSortieBanner(show);
    }
}
