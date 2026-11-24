using System;
using System.Collections.Generic;
using StayBehind.Core;

namespace StayBehind.Presentation;

public readonly record struct CorkboardPoint(float X, float Y);

public readonly record struct CorkboardRect(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public float CenterY => Y + (Height * 0.5f);
    public bool Contains(float px, float py) => px >= X && px <= Right && py >= Y && py <= Bottom;
}

public enum CorkboardPinState { Rumoured = 0, Verified = 1, Prepared = 2, Burned = 3 }

public enum CorkboardYarnStyle { SolidAnd = 0, DashedOr = 1 }

public sealed record CorkboardYarnLayout(
    string FromId,
    string ToId,
    CorkboardPoint Start,
    CorkboardPoint End,
    CorkboardYarnStyle YarnStyle);

public sealed record CorkboardVhfLureButtonState(bool IsEnabled, bool IsArmed, string Label);

public sealed class CorkboardCardLayout
{
    public string NodeId { get; init; } = "";
    public string Title { get; init; } = "";
    public string BriefNote { get; init; } = "";
    public int Tier { get; init; }
    public SabotageNodeKindDto Kind { get; init; }
    public CorkboardPinState PinState { get; init; }
    public string PinStatusLabel { get; init; } = "";
    public string PoiInstanceId { get; init; } = "";
    public string PoiLabel { get; init; } = "";
    public bool IsBurnable { get; init; }
    public int HardeningLevel { get; init; }
    public bool FloodlightsActive { get; init; }
    public bool BuddyPairsEnabled { get; init; }
    public string HardeningSummary { get; init; } = "";
    public int DormantPrepCount { get; init; }
    public string DormantPrepBadge { get; init; } = "";
    public string DormantPrepSummary { get; init; } = "";
    public CorkboardRect Rect { get; init; }
    public CorkboardPoint LeftPin { get; init; }
    public CorkboardPoint RightPin { get; init; }
}

public sealed class CorkboardInspectorState
{
    public bool HasCard { get; init; }
    public string ActiveNodeId { get; init; } = "";
    public string Title { get; init; } = "";
    public string BriefNote { get; init; } = "";
    public string PinStatusLabel { get; init; } = "";
    public string PoiInstanceId { get; init; } = "";
    public string PoiLabel { get; init; } = "";
    public string HardeningSummary { get; init; } = "";
    public string DormantPrepSummary { get; init; } = "";
    public string SummaryText { get; init; } = "";
    public string[] HighlightedNodeIds { get; init; } = Array.Empty<string>();
}

public sealed class CorkboardLayoutResult
{
    public float CanvasWidth { get; init; }
    public float CanvasHeight { get; init; }
    public string[] ColumnHeaders { get; init; } = Array.Empty<string>();
    public int NightsRemaining { get; init; }
    public int OperationalClockTotalNights { get; init; }
    public bool IsHeadworksVulnerable { get; init; }
    public bool IsHeadworksDestroyed { get; init; }
    public string CountdownSummary { get; init; } = "";
    public CorkboardCardLayout[] Cards { get; init; } = Array.Empty<CorkboardCardLayout>();
    public CorkboardYarnLayout[] Yarns { get; init; } = Array.Empty<CorkboardYarnLayout>();
}

/// <summary>
/// Pure-C# deterministic 4-column OB Corkboard layout, yarn routing, and interaction helpers.
/// </summary>
public static class CorkboardLayoutModel
{
    private const int TierCount = 4;

    private static readonly string[] DefaultColumnHeaders =
    {
        "INTEL SOURCES",
        "ACCESS & SUB-SYSTEMS",
        "HEADWORKS VECTORS",
        "BUNKER HEADWORKS"
    };

    public static CorkboardLayoutResult ComputeLayout(
        SabotageGraphSnapshotDto snapshot,
        float canvasWidth,
        float canvasHeight)
    {
        float safeW = Math.Max(1f, canvasWidth);
        float safeH = Math.Max(1f, canvasHeight);
        if (snapshot == null || !snapshot.IsParishOperation)
        {
            return new CorkboardLayoutResult
            {
                CanvasWidth = safeW,
                CanvasHeight = safeH,
                ColumnHeaders = DefaultColumnHeaders,
                CountdownSummary = "NO ACTIVE PARISH CAMPAIGN"
            };
        }

        var hardeningByPoi = IndexHardeningByPoi(snapshot.SectorHardening);
        var dormantPrepByPoi = CorkboardDormantPrepHelper.IndexByPoi(snapshot.DormantPrepEntries);
        var buckets = BucketAndSortVisibleNodes(snapshot.Nodes);

        float marginX = Math.Min(12f, safeW * 0.03f);
        float headerH = Math.Min(36f, safeH * 0.14f);
        float bottomMargin = Math.Min(10f, safeH * 0.04f);
        float colGap = Math.Min(24f, safeW * 0.04f);
        float usableW = Math.Max(4f, safeW - (2f * marginX) - ((TierCount - 1) * colGap));
        float colW = usableW / TierCount;
        float usableH = Math.Max(12f, safeH - headerH - bottomMargin);

        var cards = new List<CorkboardCardLayout>();
        var cardById = new Dictionary<string, CorkboardCardLayout>(StringComparer.Ordinal);

        for (int tier = 0; tier < TierCount; tier++)
        {
            var bucket = buckets[tier];
            int count = bucket.Count;
            if (count == 0) continue;

            float colX = marginX + (tier * (colW + colGap));
            float rowGap = count <= 1 ? 0f : Math.Min(8f, Math.Max(2f, usableH / (count * 6f)));
            float cardH = Math.Min(74f, Math.Max(4f, (usableH - ((count - 1) * rowGap)) / count));
            float totalColH = (count * cardH) + ((count - 1) * rowGap);
            float startY = headerH + Math.Max(0f, (usableH - totalColH) * 0.5f);

            for (int i = 0; i < count; i++)
            {
                float cardY = startY + (i * (cardH + rowGap));
                var card = BuildCard(bucket[i], tier, new CorkboardRect(colX, cardY, colW, cardH), hardeningByPoi, dormantPrepByPoi);
                cards.Add(card);
                if (!string.IsNullOrEmpty(card.NodeId)) cardById[card.NodeId] = card;
            }
        }

        string statusSuffix = snapshot.IsHeadworksDestroyed
            ? "HEADWORKS DESTROYED"
            : snapshot.IsHeadworksVulnerable ? "HEADWORKS VULNERABLE" : "HEADWORKS SEALED";

        return new CorkboardLayoutResult
        {
            CanvasWidth = safeW,
            CanvasHeight = safeH,
            ColumnHeaders = DefaultColumnHeaders,
            NightsRemaining = snapshot.NightsRemaining,
            OperationalClockTotalNights = snapshot.OperationalClockTotalNights,
            IsHeadworksVulnerable = snapshot.IsHeadworksVulnerable,
            IsHeadworksDestroyed = snapshot.IsHeadworksDestroyed,
            CountdownSummary = $"NIGHTS LEFT: {snapshot.NightsRemaining}/{snapshot.OperationalClockTotalNights} — {statusSuffix}",
            Cards = cards.ToArray(),
            Yarns = BuildYarns(snapshot.Edges, cardById)
        };
    }

    public static string HitTestCard(CorkboardLayoutResult layout, float x, float y)
    {
        if (layout?.Cards == null) return null;
        foreach (var card in layout.Cards)
        {
            if (card.Rect.Contains(x, y)) return card.NodeId;
        }
        return null;
    }

    public static CorkboardInspectorState BuildInspectorState(
        CorkboardLayoutResult layout,
        string hoveredNodeId,
        string selectedNodeId)
    {
        if (layout?.Cards == null || layout.Cards.Length == 0) return new CorkboardInspectorState();

        string targetId = !string.IsNullOrWhiteSpace(hoveredNodeId) ? hoveredNodeId : selectedNodeId;
        if (string.IsNullOrWhiteSpace(targetId)) return new CorkboardInspectorState();

        CorkboardCardLayout active = Array.Find(layout.Cards, c => string.Equals(c.NodeId, targetId, StringComparison.Ordinal));
        if (active == null) return new CorkboardInspectorState();

        var highlighted = new List<string>();
        if (!string.IsNullOrWhiteSpace(active.PoiInstanceId))
        {
            foreach (var card in layout.Cards)
            {
                if (string.Equals(card.PoiInstanceId, active.PoiInstanceId, StringComparison.OrdinalIgnoreCase))
                    highlighted.Add(card.NodeId);
            }
        }
        else
        {
            highlighted.Add(active.NodeId);
        }

        string prepSegment = string.IsNullOrEmpty(active.DormantPrepSummary) ? "" : $" | {active.DormantPrepSummary}";
        return new CorkboardInspectorState
        {
            HasCard = true,
            ActiveNodeId = active.NodeId,
            Title = active.Title,
            BriefNote = active.BriefNote,
            PinStatusLabel = active.PinStatusLabel,
            PoiInstanceId = active.PoiInstanceId,
            PoiLabel = active.PoiLabel,
            HardeningSummary = active.HardeningSummary,
            DormantPrepSummary = active.DormantPrepSummary,
            SummaryText = $"{active.Title} [{active.PinStatusLabel}] — {active.PoiLabel} ({active.HardeningSummary}{prepSegment}): {active.BriefNote}",
            HighlightedNodeIds = highlighted.ToArray()
        };
    }

    public static string GetIntelNote(CorkboardLayoutResult layout, string hoveredNodeId, string selectedNodeId) =>
        BuildInspectorState(layout, hoveredNodeId, selectedNodeId).SummaryText;

    public static string FormatPoiLabel(string poiInstanceId)
    {
        if (string.IsNullOrWhiteSpace(poiInstanceId)) return "Parish Sector";
        string id = poiInstanceId.Trim().ToLowerInvariant();
        if (id.StartsWith("scavenge_cottage_", StringComparison.Ordinal)) return "Cottage";
        return id switch
        {
            "russian_garrison_poi" => "Bunker Headworks",
            "roadside_relay_poi" => "Roadside Relay",
            "farmstead_poi" => "Farmstead",
            "woodland_base" => "Woodland OB",
            _ => poiInstanceId.Replace('_', ' ')
        };
    }

    public static CorkboardVhfLureButtonState FormatVhfLureButtonState(SabotageGraphSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.IsParishOperation)
            return new CorkboardVhfLureButtonState(false, false, "VHF QRF LURE: UNAVAILABLE");
        if (snapshot.VhfLureConsumed)
            return new CorkboardVhfLureButtonState(false, false, "VHF QRF LURE: EXPENDED");
        if (snapshot.VhfLureArmedForNextSortie)
            return new CorkboardVhfLureButtonState(true, true, "VHF QRF LURE: ARMED (NEXT SORTIE)");
        if (snapshot.VhfLureAvailable)
            return new CorkboardVhfLureButtonState(true, false, "ARM VHF QRF LURE");
        return new CorkboardVhfLureButtonState(false, false, "VHF QRF LURE: LOCKED (NEEDS RADIO INTEL)");
    }

    private static Dictionary<string, SectorHardeningEntryDto> IndexHardeningByPoi(SectorHardeningEntryDto[] entries)
    {
        var map = new Dictionary<string, SectorHardeningEntryDto>(StringComparer.OrdinalIgnoreCase);
        if (entries == null) return map;
        foreach (var entry in entries)
        {
            if (!string.IsNullOrWhiteSpace(entry.PoiInstanceId)) map[entry.PoiInstanceId] = entry;
        }
        return map;
    }

    private static List<SabotageNodeDto>[] BucketAndSortVisibleNodes(SabotageNodeDto[] nodes)
    {
        var buckets = new List<SabotageNodeDto>[TierCount];
        for (int t = 0; t < TierCount; t++) buckets[t] = new List<SabotageNodeDto>();
        if (nodes != null)
        {
            foreach (var node in nodes)
            {
                if (node.Status != SabotageNodeStatusDto.Hidden)
                    buckets[Math.Clamp(node.Tier, 0, TierCount - 1)].Add(node);
            }
        }
        for (int t = 0; t < TierCount; t++)
        {
            buckets[t].Sort((a, b) =>
            {
                int kindCmp = ((int)a.Kind).CompareTo((int)b.Kind);
                return kindCmp != 0 ? kindCmp : string.Compare(a.Id, b.Id, StringComparison.Ordinal);
            });
        }
        return buckets;
    }

    private static CorkboardCardLayout BuildCard(
        SabotageNodeDto node,
        int tier,
        CorkboardRect rect,
        Dictionary<string, SectorHardeningEntryDto> hardeningByPoi,
        Dictionary<string, PoiDormantPrepSummary> dormantPrepByPoi)
    {
        var pinState = MapPinState(node.Status);
        string poiId = node.PoiInstanceId ?? "";
        hardeningByPoi.TryGetValue(poiId, out var hardening);
        dormantPrepByPoi.TryGetValue(poiId, out var prep);
        return new CorkboardCardLayout
        {
            NodeId = node.Id ?? "",
            Title = node.Title ?? "",
            BriefNote = node.BriefNote ?? "",
            Tier = tier,
            Kind = node.Kind,
            PinState = pinState,
            PinStatusLabel = FormatPinStatusLabel(pinState),
            PoiInstanceId = poiId,
            PoiLabel = FormatPoiLabel(poiId),
            IsBurnable = node.IsBurnable,
            HardeningLevel = hardening.HardeningLevel,
            FloodlightsActive = hardening.FloodlightsActive,
            BuddyPairsEnabled = hardening.BuddyPairsEnabled,
            HardeningSummary = FormatHardeningSummary(hardening.HardeningLevel, hardening.FloodlightsActive, hardening.BuddyPairsEnabled),
            DormantPrepCount = prep.Count,
            DormantPrepBadge = prep.Badge ?? "",
            DormantPrepSummary = prep.Summary ?? "",
            Rect = rect,
            LeftPin = new CorkboardPoint(rect.X, rect.CenterY),
            RightPin = new CorkboardPoint(rect.Right, rect.CenterY)
        };
    }

    private static CorkboardYarnLayout[] BuildYarns(
        SabotageEdgeDto[] edges,
        Dictionary<string, CorkboardCardLayout> cardById)
    {
        if (edges == null || edges.Length == 0) return Array.Empty<CorkboardYarnLayout>();
        var list = new List<CorkboardYarnLayout>();
        foreach (var edge in edges)
        {
            if (string.IsNullOrEmpty(edge.FromId) || string.IsNullOrEmpty(edge.ToId)) continue;
            if (!cardById.TryGetValue(edge.FromId, out var fromCard) || !cardById.TryGetValue(edge.ToId, out var toCard)) continue;
            var style = edge.GateKind == SabotageGateKindDto.OrGate ? CorkboardYarnStyle.DashedOr : CorkboardYarnStyle.SolidAnd;
            list.Add(new CorkboardYarnLayout(fromCard.NodeId, toCard.NodeId, fromCard.RightPin, toCard.LeftPin, style));
        }
        list.Sort((a, b) =>
        {
            int fromCmp = string.Compare(a.FromId, b.FromId, StringComparison.Ordinal);
            if (fromCmp != 0) return fromCmp;
            int toCmp = string.Compare(a.ToId, b.ToId, StringComparison.Ordinal);
            return toCmp != 0 ? toCmp : ((int)a.YarnStyle).CompareTo((int)b.YarnStyle);
        });
        return list.ToArray();
    }

    private static CorkboardPinState MapPinState(SabotageNodeStatusDto status) =>
        status switch
        {
            SabotageNodeStatusDto.Verified => CorkboardPinState.Verified,
            SabotageNodeStatusDto.Prepared => CorkboardPinState.Prepared,
            SabotageNodeStatusDto.Burned => CorkboardPinState.Burned,
            _ => CorkboardPinState.Rumoured
        };

    private static string FormatPinStatusLabel(CorkboardPinState state) =>
        state switch
        {
            CorkboardPinState.Verified => "VERIFIED",
            CorkboardPinState.Prepared => "PREPARED",
            CorkboardPinState.Burned => "BURNED",
            _ => "RUMOURED"
        };

    private static string FormatHardeningSummary(int level, bool floodlights, bool buddyPairs)
    {
        string levelText = level switch { >= 2 => "LOCKED DOWN", 1 => "ALERTED", _ => "BASELINE" };
        var tags = new List<string> { levelText };
        if (floodlights) tags.Add("FLOODLIGHTS");
        if (buddyPairs) tags.Add("BUDDY PAIRS");
        return string.Join(" | ", tags);
    }
}
