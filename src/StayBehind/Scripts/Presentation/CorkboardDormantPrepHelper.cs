using System;
using System.Collections.Generic;
using StayBehind.Core;

namespace StayBehind.Presentation;

internal readonly record struct PoiDormantPrepSummary(int Count, string Badge, string Summary);

internal static class CorkboardDormantPrepHelper
{
    public static Dictionary<string, PoiDormantPrepSummary> IndexByPoi(DormantPrepEntryDto[] entries)
    {
        var result = new Dictionary<string, PoiDormantPrepSummary>(StringComparer.OrdinalIgnoreCase);
        if (entries == null || entries.Length == 0)
        {
            return result;
        }

        var grouped = new Dictionary<string, List<DormantPrepEntryDto>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            if (string.IsNullOrWhiteSpace(entry.PoiInstanceId))
            {
                continue;
            }

            if (!grouped.TryGetValue(entry.PoiInstanceId, out var list))
            {
                list = new List<DormantPrepEntryDto>();
                grouped[entry.PoiInstanceId] = list;
            }

            list.Add(entry);
        }

        foreach (var pair in grouped)
        {
            int count = pair.Value.Count;
            if (count <= 0)
            {
                continue;
            }

            result[pair.Key] = new PoiDormantPrepSummary(count, $"PREP {count}", FormatSummary(pair.Value));
        }

        return result;
    }

    private static string FormatSummary(List<DormantPrepEntryDto> entries)
    {
        int breaches = 0;
        int caches = 0;
        int charges = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            switch (entries[i].PrepKind)
            {
                case DormantPrepKindDto.QuietBreach:
                    breaches++;
                    break;
                case DormantPrepKindDto.ForwardCache:
                    caches++;
                    break;
                default:
                    charges++;
                    break;
            }
        }

        var parts = new List<string>(3);
        if (breaches > 0) parts.Add(breaches == 1 ? "1 breach" : $"{breaches} breaches");
        if (caches > 0) parts.Add(caches == 1 ? "1 cache" : $"{caches} caches");
        if (charges > 0) parts.Add(charges == 1 ? "1 charge" : $"{charges} charges");
        return $"PREP {entries.Count}: {string.Join(", ", parts)}";
    }
}
