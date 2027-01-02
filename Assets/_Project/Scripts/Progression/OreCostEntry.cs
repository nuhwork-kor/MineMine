using System;
using System.Collections.Generic;

// 골드 대신 원석으로 비용을 내는 v4 경제의 공용 비용 1종.
// Inspector/JSON 직렬화가 단순하도록 필드 이름을 그대로 둔다.
[Serializable]
public struct OreCostEntry
{
    public string OreId;
    public int Amount;
}

/// <summary>
/// 강화·진화·해금 비용 규칙(v4 확정): 1~5종, 중복 없음, 양수,
/// 반드시 하나의 광산에서 얻는 일반 원석 안에서만 요구한다(다른 광산 원석 섞기 금지).
/// </summary>
public static class OreCostRules
{
    public const int MaxKinds = 5;

    public static bool IsValid(IReadOnlyList<OreCostEntry> cost, MineZoneSO zone, out string error)
    {
        error = null;
        if (cost == null || cost.Count == 0)
        {
            error = "비용 목록이 비어 있습니다.";
            return false;
        }

        if (cost.Count > MaxKinds)
        {
            error = $"비용 원석이 {cost.Count}종입니다. 최대 {MaxKinds}종만 허용합니다.";
            return false;
        }

        if (zone == null)
        {
            error = "기준 광산이 없습니다.";
            return false;
        }

        for (int i = 0; i < cost.Count; i++)
        {
            OreCostEntry entry = cost[i];
            if (string.IsNullOrWhiteSpace(entry.OreId))
            {
                error = $"{i}번째 원석 ID가 비어 있습니다.";
                return false;
            }

            if (entry.Amount <= 0)
            {
                error = $"{entry.OreId} 수량이 {entry.Amount}입니다. 양수여야 합니다.";
                return false;
            }

            for (int j = 0; j < i; j++)
            {
                if (cost[j].OreId == entry.OreId)
                {
                    error = $"{entry.OreId} 원석이 중복되었습니다.";
                    return false;
                }
            }

            if (!IsRegularOreOf(zone, entry.OreId))
            {
                error = $"{entry.OreId}는 '{zone.ZoneName}'({zone.ZoneId})의 일반 원석이 아닙니다.";
                return false;
            }
        }

        return true;
    }

    public static bool IsRegularOreOf(MineZoneSO zone, string oreId)
    {
        if (zone == null || string.IsNullOrEmpty(oreId))
        {
            return false;
        }

        IReadOnlyList<OreDataSO> ores = zone.RegularOres;
        for (int i = 0; i < ores.Count; i++)
        {
            OreDataSO ore = ores[i];
            if (ore != null && ore.Id == oreId)
            {
                return true;
            }
        }

        return false;
    }

    public static int SumAmount(IReadOnlyList<OreCostEntry> cost)
    {
        if (cost == null)
        {
            return 0;
        }

        long total = 0;
        for (int i = 0; i < cost.Count; i++)
        {
            total += Math.Max(0, cost[i].Amount);
        }

        return total > int.MaxValue ? int.MaxValue : (int)total;
    }
}
