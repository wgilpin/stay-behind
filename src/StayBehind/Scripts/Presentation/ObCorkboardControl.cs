using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Custom <c>_Draw()</c> control rendering the 4-tier OB Corkboard causal sabotage graph,
/// solid AND / dashed OR yarn lines, coloured brass pins, sector hardening badges, and tooltips.
/// </summary>
public partial class ObCorkboardControl : Control
{
    private SabotageGraphSnapshotDto _snapshot = SabotageGraphSnapshotDto.Empty;
    private CorkboardLayoutResult _layout = new();
    private CorkboardInspectorState _inspector = new();
    private readonly HashSet<string> _highlightedIds = new(StringComparer.Ordinal);
    private string _hoveredNodeId;
    private string _selectedNodeId;
    private float _lastLayoutWidth;
    private float _lastLayoutHeight;

    public event Action<CorkboardInspectorState> InspectorChanged;

    public CorkboardLayoutResult CurrentLayout => _layout;
    public CorkboardInspectorState CurrentInspectorState => _inspector;
    public string SelectedNodeId => _selectedNodeId ?? string.Empty;
    public string HoveredNodeId => _hoveredNodeId ?? string.Empty;
    public int CardCount => _layout?.Cards?.Length ?? 0;
    public int YarnCount => _layout?.Yarns?.Length ?? 0;
    public string CountdownSummary => _layout?.CountdownSummary ?? string.Empty;
    public string GetIntelNote() => _inspector?.SummaryText ?? string.Empty;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        RecomputeLayout();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
        {
            RecomputeLayout();
            QueueRedraw();
        }
        else if (what == NotificationMouseExit && _hoveredNodeId != null)
        {
            _hoveredNodeId = null;
            RefreshInspector();
            QueueRedraw();
        }
    }

    public void SetSnapshot(SabotageGraphSnapshotDto snapshot)
    {
        _snapshot = snapshot ?? SabotageGraphSnapshotDto.Empty;
        RecomputeLayout();
        if (!string.IsNullOrEmpty(_selectedNodeId) && !ContainsCard(_selectedNodeId)) _selectedNodeId = null;
        if (!string.IsNullOrEmpty(_hoveredNodeId) && !ContainsCard(_hoveredNodeId)) _hoveredNodeId = null;
        RefreshInspector();
        QueueRedraw();
    }

    public bool TryGetCardCenter(string nodeId, out Vector2 center)
    {
        if (!string.IsNullOrWhiteSpace(nodeId) && _layout?.Cards != null)
        {
            for (int i = 0; i < _layout.Cards.Length; i++)
            {
                var card = _layout.Cards[i];
                if (string.Equals(card.NodeId, nodeId, StringComparison.Ordinal))
                {
                    center = new Vector2(card.Rect.X + (card.Rect.Width * 0.5f), card.Rect.Y + (card.Rect.Height * 0.5f));
                    return true;
                }
            }
        }

        center = Vector2.Zero;
        return false;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            string hit = CorkboardLayoutModel.HitTestCard(_layout, motion.Position.X, motion.Position.Y);
            if (!string.Equals(hit, _hoveredNodeId, StringComparison.Ordinal))
            {
                _hoveredNodeId = hit;
                RefreshInspector();
                QueueRedraw();
            }
        }
        else if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left && button.Pressed)
        {
            _selectedNodeId = CorkboardLayoutModel.HitTestCard(_layout, button.Position.X, button.Position.Y);
            RefreshInspector();
            QueueRedraw();
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        Vector2 canvas = ResolveCanvasSize();
        if (Math.Abs(canvas.X - _lastLayoutWidth) > 0.5f || Math.Abs(canvas.Y - _lastLayoutHeight) > 0.5f)
            RecomputeLayout();

        DrawBoardBackdrop(canvas);
        DrawHeaderAndColumns(canvas);
        DrawYarns();
        DrawCards();
    }

    private Vector2 ResolveCanvasSize()
    {
        float width = Size.X > 1f ? Size.X : (CustomMinimumSize.X > 1f ? CustomMinimumSize.X : 960f);
        float height = Size.Y > 1f ? Size.Y : (CustomMinimumSize.Y > 1f ? CustomMinimumSize.Y : 224f);
        return new Vector2(width, height);
    }

    private void RecomputeLayout()
    {
        Vector2 canvas = ResolveCanvasSize();
        _lastLayoutWidth = canvas.X;
        _lastLayoutHeight = canvas.Y;
        _layout = CorkboardLayoutModel.ComputeLayout(_snapshot, canvas.X, canvas.Y);
    }

    private bool ContainsCard(string nodeId)
    {
        if (_layout?.Cards == null) return false;
        for (int i = 0; i < _layout.Cards.Length; i++)
        {
            if (string.Equals(_layout.Cards[i].NodeId, nodeId, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private void RefreshInspector()
    {
        _inspector = CorkboardLayoutModel.BuildInspectorState(_layout, _hoveredNodeId, _selectedNodeId);
        _highlightedIds.Clear();
        if (_inspector.HighlightedNodeIds != null)
        {
            for (int i = 0; i < _inspector.HighlightedNodeIds.Length; i++)
                _highlightedIds.Add(_inspector.HighlightedNodeIds[i]);
        }

        InspectorChanged?.Invoke(_inspector);
    }

    private void DrawBoardBackdrop(Vector2 canvas)
    {
        var boardRect = new Rect2(Vector2.Zero, canvas);
        DrawRect(boardRect, new Color(0.11f, 0.095f, 0.075f, 0.98f));
        DrawRect(boardRect, new Color(0.42f, 0.36f, 0.25f, 0.92f), filled: false, width: 2.0f);
    }

    private void DrawHeaderAndColumns(Vector2 canvas)
    {
        Font font = GetThemeDefaultFont();
        if (font == null) return;

        Color bannerBg = _layout.IsHeadworksDestroyed
            ? new Color(0.08f, 0.22f, 0.12f, 0.95f)
            : _layout.IsHeadworksVulnerable
                ? new Color(0.24f, 0.18f, 0.06f, 0.95f)
                : _layout.NightsRemaining <= 2
                    ? new Color(0.25f, 0.09f, 0.08f, 0.95f)
                    : new Color(0.14f, 0.14f, 0.12f, 0.95f);

        DrawRect(new Rect2(2f, 2f, Math.Max(1f, canvas.X - 4f), 16f), bannerBg);
        DrawString(font, new Vector2(8f, 14f), _layout.CountdownSummary ?? string.Empty, HorizontalAlignment.Left, Math.Max(1f, canvas.X - 16f), 11, new Color(0.95f, 0.93f, 0.84f));

        string[] headers = _layout.ColumnHeaders ?? Array.Empty<string>();
        int cols = Math.Min(4, headers.Length);
        if (cols <= 0) return;

        float marginX = Math.Min(12f, canvas.X * 0.03f);
        float colGap = Math.Min(24f, canvas.X * 0.04f);
        float colW = Math.Max(4f, (canvas.X - (2f * marginX) - (3f * colGap)) / 4f);
        for (int i = 0; i < cols; i++)
        {
            float colX = marginX + (i * (colW + colGap));
            DrawString(font, new Vector2(colX, 30f), headers[i], HorizontalAlignment.Left, colW, 10, new Color(0.76f, 0.80f, 0.72f, 0.95f));
        }
    }

    private void DrawYarns()
    {
        if (_layout?.Yarns == null) return;
        var andColor = new Color(0.84f, 0.30f, 0.24f, 0.92f);
        var orColor = new Color(0.94f, 0.78f, 0.34f, 0.90f);

        for (int i = 0; i < _layout.Yarns.Length; i++)
        {
            var yarn = _layout.Yarns[i];
            var start = new Vector2(yarn.Start.X, yarn.Start.Y);
            var end = new Vector2(yarn.End.X, yarn.End.Y);
            if (yarn.YarnStyle == CorkboardYarnStyle.SolidAnd)
                DrawLine(start, end, andColor, 2.0f, antialiased: true);
            else
                DrawDashedSegment(start, end, orColor, 1.8f, 7.0f, 5.0f);
        }
    }

    private void DrawDashedSegment(Vector2 start, Vector2 end, Color color, float width, float dashLength, float gapLength)
    {
        Vector2 delta = end - start;
        float totalLength = delta.Length();
        if (totalLength <= 0.5f) return;

        Vector2 dir = delta / totalLength;
        float step = dashLength + gapLength;
        for (float d = 0f; d < totalLength; d += step)
        {
            float segEnd = Math.Min(totalLength, d + dashLength);
            DrawLine(start + (dir * d), start + (dir * segEnd), color, width, antialiased: true);
        }
    }

    private void DrawCards()
    {
        if (_layout?.Cards == null) return;
        Font font = GetThemeDefaultFont();
        for (int i = 0; i < _layout.Cards.Length; i++)
        {
            var card = _layout.Cards[i];
            var rect = new Rect2(card.Rect.X, card.Rect.Y, card.Rect.Width, card.Rect.Height);
            bool isSectorHighlighted = _highlightedIds.Contains(card.NodeId);
            bool isActive = string.Equals(_inspector.ActiveNodeId, card.NodeId, StringComparison.Ordinal);

            DrawRect(rect, ResolveCardFillColor(card.PinState));
            DrawRect(rect, ResolveCardBorderColor(card.PinState), filled: false, width: 1.2f);
            if (isSectorHighlighted)
            {
                DrawRect(rect.Grow(2.0f), isActive ? new Color(0.98f, 0.92f, 0.52f) : new Color(0.90f, 0.72f, 0.28f), filled: false, width: isActive ? 2.4f : 1.6f);
            }

            if (card.PinState == CorkboardPinState.Burned)
                DrawLine(rect.Position, rect.Position + rect.Size, new Color(0.82f, 0.24f, 0.22f, 0.75f), 1.4f, antialiased: true);

            DrawCircle(new Vector2(card.LeftPin.X, card.LeftPin.Y), 2.5f, new Color(0.76f, 0.68f, 0.44f));
            DrawCircle(new Vector2(card.RightPin.X, card.RightPin.Y), 2.5f, new Color(0.76f, 0.68f, 0.44f));
            DrawCircle(new Vector2(card.Rect.X + 9f, card.Rect.Y + 9f), 4.2f, ResolveBrassPinColor(card.PinState));

            if (font != null && card.Rect.Width > 24f && card.Rect.Height > 14f)
            {
                Color textColor = card.PinState == CorkboardPinState.Burned ? new Color(0.72f, 0.56f, 0.54f) : new Color(0.94f, 0.93f, 0.87f);
                DrawString(font, new Vector2(card.Rect.X + 16f, card.Rect.Y + 13f), card.Title, HorizontalAlignment.Left, Math.Max(1f, card.Rect.Width - 20f), 10, textColor);
                if (card.Rect.Height >= 26f)
                    DrawString(font, new Vector2(card.Rect.X + 6f, card.Rect.Y + card.Rect.Height - 5f), FormatCardBadge(card), HorizontalAlignment.Left, Math.Max(1f, card.Rect.Width - 12f), 9, ResolveBadgeColor(card));
            }
        }
    }

    private static string FormatCardBadge(CorkboardCardLayout card)
    {
        string hardeningTag = card.HardeningLevel >= 2 ? "LOCK" : card.HardeningLevel == 1 ? "ALRT" : "BASE";
        string suffix = (card.FloodlightsActive, card.BuddyPairsEnabled) switch
        {
            (true, true) => " FL+BP",
            (true, false) => " FL",
            (false, true) => " BP",
            _ => ""
        };
        string prep = string.IsNullOrEmpty(card.DormantPrepBadge) ? "" : $" {card.DormantPrepBadge}";
        return $"{card.PinStatusLabel} | {hardeningTag}{suffix}{prep}";
    }

    private static Color ResolveCardFillColor(CorkboardPinState state) => state switch
    {
        CorkboardPinState.Prepared => new Color(0.11f, 0.21f, 0.14f, 0.96f),
        CorkboardPinState.Verified => new Color(0.20f, 0.19f, 0.14f, 0.96f),
        CorkboardPinState.Burned => new Color(0.16f, 0.10f, 0.10f, 0.95f),
        _ => new Color(0.14f, 0.16f, 0.18f, 0.94f)
    };

    private static Color ResolveCardBorderColor(CorkboardPinState state) => state switch
    {
        CorkboardPinState.Prepared => new Color(0.34f, 0.78f, 0.46f, 0.92f),
        CorkboardPinState.Verified => new Color(0.84f, 0.72f, 0.34f, 0.90f),
        CorkboardPinState.Burned => new Color(0.74f, 0.26f, 0.24f, 0.88f),
        _ => new Color(0.46f, 0.54f, 0.62f, 0.82f)
    };

    private static Color ResolveBrassPinColor(CorkboardPinState state) => state switch
    {
        CorkboardPinState.Prepared => new Color(0.32f, 0.92f, 0.48f),
        CorkboardPinState.Verified => new Color(0.96f, 0.80f, 0.26f),
        CorkboardPinState.Burned => new Color(0.88f, 0.26f, 0.24f),
        _ => new Color(0.56f, 0.68f, 0.82f)
    };

    private static Color ResolveBadgeColor(CorkboardCardLayout card) =>
        (card.HardeningLevel >= 2 || card.BuddyPairsEnabled) ? new Color(0.96f, 0.54f, 0.38f)
        : (card.HardeningLevel == 1 || card.FloodlightsActive) ? new Color(0.94f, 0.80f, 0.40f)
        : card.DormantPrepCount > 0 ? new Color(0.54f, 0.88f, 0.78f)
        : new Color(0.74f, 0.80f, 0.72f);
}
