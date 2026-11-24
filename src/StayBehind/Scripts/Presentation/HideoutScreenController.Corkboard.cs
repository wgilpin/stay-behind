using Godot;
using StayBehind.Core;
using System;

namespace StayBehind.Presentation;

/// <summary>
/// Programmatic OB Corkboard panel, intel note bar, and Arm VHF QRF Lure toggle inside HideoutScreen.
/// </summary>
public partial class HideoutScreenController
{
    private PanelContainer _corkboardPanel;
    private Label _corkboardStatusLabel;
    private Button _armVhfLureButton;
    private ObCorkboardControl _corkboardControl;
    private Label _corkboardIntelNoteLabel;

    public static bool ShouldShowCorkboardPanel(bool isParishOperation) => isParishOperation;

    public static CorkboardVhfLureButtonState ResolveVhfLureButtonState(SabotageGraphSnapshotDto snapshot) =>
        CorkboardLayoutModel.FormatVhfLureButtonState(snapshot);

    public static string FormatCorkboardIntelBarText(CorkboardInspectorState inspector)
    {
        if (inspector != null && inspector.HasCard && !string.IsNullOrWhiteSpace(inspector.SummaryText))
        {
            return $"INTEL NOTE: {inspector.SummaryText}";
        }

        return "INTEL NOTE: SELECT OR HOVER A PINNED CARD TO INSPECT LEAD & SECTOR HARDENING";
    }

    private void InitializeCorkboardUi()
    {
        if (_corkboardPanel != null)
        {
            return;
        }

        var mainStack = GetNodeOrNull<VBoxContainer>("CenterContainer/HideoutPanel/MarginContainer/MainStack");
        if (mainStack == null)
        {
            return;
        }

        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.08f, 0.09f, 0.92f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.36f, 0.44f, 0.38f, 0.85f),
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusBottomLeft = 4
        };

        _corkboardPanel = new PanelContainer
        {
            Name = "CorkboardPanel",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false
        };
        _corkboardPanel.AddThemeStyleboxOverride("panel", panelStyle);

        var margin = new MarginContainer
        {
            Name = "CorkboardMargin",
            MouseFilter = MouseFilterEnum.Ignore
        };
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        _corkboardPanel.AddChild(margin);

        var stack = new VBoxContainer
        {
            Name = "CorkboardStack",
            MouseFilter = MouseFilterEnum.Ignore
        };
        stack.AddThemeConstantOverride("separation", 4);
        margin.AddChild(stack);

        var headerRow = new HBoxContainer
        {
            Name = "CorkboardHeaderRow",
            MouseFilter = MouseFilterEnum.Ignore
        };
        headerRow.AddThemeConstantOverride("separation", 12);
        stack.AddChild(headerRow);

        var titleLabel = new Label
        {
            Name = "CorkboardTitleLabel",
            Text = "OB CORKBOARD // SABOTAGE GRAPH",
            MouseFilter = MouseFilterEnum.Ignore
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 13);
        titleLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.92f, 0.80f));
        headerRow.AddChild(titleLabel);

        _corkboardStatusLabel = new Label
        {
            Name = "CorkboardStatusLabel",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _corkboardStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        _corkboardStatusLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.86f, 0.52f));
        headerRow.AddChild(_corkboardStatusLabel);

        _armVhfLureButton = new Button
        {
            Name = "ArmVhfLureButton",
            Text = "VHF QRF LURE: LOCKED (NEEDS RADIO INTEL)",
            ToggleMode = true,
            Disabled = true,
            Visible = false,
            FocusMode = FocusModeEnum.None,
            MouseFilter = MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(300f, 26f)
        };
        _armVhfLureButton.AddThemeFontSizeOverride("font_size", 12);
        _armVhfLureButton.Pressed += OnArmVhfLureButtonPressed;
        headerRow.AddChild(_armVhfLureButton);

        _corkboardControl = new ObCorkboardControl
        {
            Name = "ObCorkboardControl",
            CustomMinimumSize = new Vector2(960f, 224f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Stop
        };
        _corkboardControl.InspectorChanged += OnCorkboardInspectorChanged;
        stack.AddChild(_corkboardControl);

        _corkboardIntelNoteLabel = new Label
        {
            Name = "CorkboardIntelNoteLabel",
            Text = FormatCorkboardIntelBarText(null),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _corkboardIntelNoteLabel.AddThemeFontSizeOverride("font_size", 12);
        _corkboardIntelNoteLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.92f, 0.84f));
        stack.AddChild(_corkboardIntelNoteLabel);

        mainStack.AddChild(_corkboardPanel);
        var threatPanel = mainStack.GetNodeOrNull<Node>("ThreatPanel");
        if (threatPanel != null)
        {
            mainStack.MoveChild(_corkboardPanel, threatPanel.GetIndex() + 1);
        }
    }

    private void RefreshCorkboardUi(OperationSnapshotDto snapshot)
    {
        if (_corkboardPanel == null)
        {
            return;
        }

        bool isParish = ShouldShowCorkboardPanel(snapshot != null && snapshot.IsParishOperation);
        _corkboardPanel.Visible = isParish;
        if (_armVhfLureButton != null)
        {
            _armVhfLureButton.Visible = isParish;
        }

        if (!isParish)
        {
            _corkboardControl?.SetSnapshot(SabotageGraphSnapshotDto.Empty);
            if (_corkboardIntelNoteLabel != null)
            {
                _corkboardIntelNoteLabel.Text = FormatCorkboardIntelBarText(null);
            }

            return;
        }

        var session = ResolveOperationSession();
        var graph = session != null ? session.GetSabotageGraphSnapshot() : SabotageGraphSnapshotDto.Empty;
        _corkboardControl?.SetSnapshot(graph);

        if (_corkboardStatusLabel != null)
        {
            _corkboardStatusLabel.Text = FormatParishGraphStatusText(graph);
        }

        if (_armVhfLureButton != null)
        {
            var lureState = ResolveVhfLureButtonState(graph);
            _armVhfLureButton.Text = lureState.Label;
            _armVhfLureButton.Disabled = !lureState.IsEnabled;
            _armVhfLureButton.ButtonPressed = lureState.IsArmed;
        }

        if (_corkboardIntelNoteLabel != null)
        {
            _corkboardIntelNoteLabel.Text = FormatCorkboardIntelBarText(_corkboardControl?.CurrentInspectorState);
        }
    }

    private void OnCorkboardInspectorChanged(CorkboardInspectorState inspector)
    {
        if (_corkboardIntelNoteLabel != null)
        {
            _corkboardIntelNoteLabel.Text = FormatCorkboardIntelBarText(inspector);
        }
    }

    private void OnArmVhfLureButtonPressed()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return;
        }

        bool currentlyArmed = session.GetSabotageGraphSnapshot().VhfLureArmedForNextSortie;
        session.SetVhfLureArmed(!currentlyArmed);
        if (!IsInsideTree())
        {
            RefreshCurrentSnapshot();
        }
    }

    public Button GetArmVhfLureButtonForTest() => _armVhfLureButton;

    public Godot.Collections.Dictionary GetCorkboardUiSummaryForTest()
    {
        var highlighted = new Godot.Collections.Array<string>();
        var allCards = new Godot.Collections.Array<string>();
        string firstCardId = "";
        string firstCardPoiId = "";

        var inspector = _corkboardControl?.CurrentInspectorState;
        if (inspector?.HighlightedNodeIds != null)
        {
            for (int i = 0; i < inspector.HighlightedNodeIds.Length; i++)
            {
                highlighted.Add(inspector.HighlightedNodeIds[i]);
            }
        }

        var cards = _corkboardControl?.CurrentLayout?.Cards;
        if (cards != null && cards.Length > 0)
        {
            firstCardId = cards[0].NodeId ?? "";
            firstCardPoiId = cards[0].PoiInstanceId ?? "";
            for (int i = 0; i < cards.Length; i++)
            {
                allCards.Add(cards[i].NodeId ?? "");
            }
        }

        return new Godot.Collections.Dictionary
        {
            ["mounted"] = _corkboardPanel != null && _corkboardControl != null && _armVhfLureButton != null,
            ["panel_visible"] = _corkboardPanel != null && _corkboardPanel.Visible,
            ["card_count"] = _corkboardControl?.CardCount ?? 0,
            ["yarn_count"] = _corkboardControl?.YarnCount ?? 0,
            ["countdown_summary"] = _corkboardControl?.CountdownSummary ?? "",
            ["selected_node_id"] = _corkboardControl?.SelectedNodeId ?? "",
            ["highlighted_node_ids"] = highlighted,
            ["intel_note_text"] = _corkboardIntelNoteLabel?.Text ?? "",
            ["vhf_button_visible"] = _armVhfLureButton != null && _armVhfLureButton.Visible,
            ["vhf_button_disabled"] = _armVhfLureButton == null || _armVhfLureButton.Disabled,
            ["vhf_button_pressed"] = _armVhfLureButton != null && _armVhfLureButton.ButtonPressed,
            ["vhf_button_text"] = _armVhfLureButton?.Text ?? "",
            ["first_card_id"] = firstCardId,
            ["first_card_poi_id"] = firstCardPoiId,
            ["all_card_ids"] = allCards
        };
    }

    public Godot.Collections.Dictionary SelectCorkboardCardForTest(string nodeId)
    {
        if (_corkboardControl != null && _corkboardControl.TryGetCardCenter(nodeId, out var center))
        {
            _corkboardControl._GuiInput(new InputEventMouseMotion { Position = center });
            _corkboardControl._GuiInput(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left,
                Pressed = true,
                Position = center
            });
        }

        return GetCorkboardUiSummaryForTest();
    }
}
