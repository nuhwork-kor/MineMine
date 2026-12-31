using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class OreSpatialGrid
{
    // 월드 경계와 무관하게 고정 배열을 순환해서 쓴다. 비트 마스크를 위해 한 변은 2의 거듭제곱으로 둔다.
    private const int CellsPerAxis = 64;
    private const int CellMask = CellsPerAxis - 1;

    private readonly float _cellSize;
    private readonly List<OreInstance>[] _buckets = new List<OreInstance>[CellsPerAxis * CellsPerAxis];

    public int CellCount => _buckets.Length;

    public OreSpatialGrid(float cellSize)
    {
        _cellSize = cellSize > 0f ? cellSize : 1f;
    }

    public void Clear()
    {
        for (int i = 0; i < _buckets.Length; i++)
        {
            _buckets[i]?.Clear();
        }
    }

    public void Insert(OreInstance ore)
    {
        if (ore == null)
        {
            return;
        }

        int index = GetBucketIndex(ToCell(ore.Position.x), ToCell(ore.Position.y));
        List<OreInstance> bucket = _buckets[index] ??= new List<OreInstance>();
        if (!bucket.Contains(ore))
        {
            bucket.Add(ore);
        }
    }

    public bool Remove(OreInstance ore)
    {
        if (ore == null)
        {
            return false;
        }

        int index = GetBucketIndex(ToCell(ore.Position.x), ToCell(ore.Position.y));
        return _buckets[index]?.Remove(ore) ?? false;
    }

    // 호출자는 최대 결과 수만큼 버퍼 용량을 미리 확보해 조회 중 배열 확장을 막는다.
    public int QueryCircle(Vector2 center, float radius, List<OreInstance> resultBuffer)
    {
        resultBuffer.Clear();
        if (radius <= 0f)
        {
            return 0;
        }

        GetCellRange(center.x, radius, out int minX, out int width);
        GetCellRange(center.y, radius, out int minY, out int height);
        float radiusSquared = radius * radius;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                List<OreInstance> bucket = _buckets[GetBucketIndex(minX + x, minY + y)];
                if (bucket == null)
                {
                    continue;
                }

                // 멀리 떨어진 셀이 같은 버킷을 공유할 수 있어 최종 판정은 월드 좌표로 한다.
                for (int i = 0; i < bucket.Count; i++)
                {
                    OreInstance ore = bucket[i];
                    if ((ore.Position - center).sqrMagnitude <= radiusSquared)
                    {
                        resultBuffer.Add(ore);
                    }
                }
            }
        }

        return resultBuffer.Count;
    }

    private int ToCell(float coordinate)
    {
        // 음수 좌표도 원점 기준으로 같은 크기의 셀에 들어가도록 내림한다.
        double cell = Math.Floor((double)coordinate / _cellSize);
        return (int)Math.Clamp(cell, int.MinValue, int.MaxValue);
    }

    private void GetCellRange(float center, float radius, out int first, out int count)
    {
        first = ToCell(center - radius);
        int last = ToCell(center + radius);
        // 원의 경계 상자가 배열보다 넓어도 축마다 한 바퀴만 돌면 모든 버킷을 한 번씩 방문한다.
        count = (int)Math.Min(CellsPerAxis, (long)last - first + 1);
    }

    // 64(2의 거듭제곱) 고정 배열이라 나머지(%) 대신 빠른 비트 연산(& CellMask)으로 인덱스를 순환한다.
    private static int GetBucketIndex(int x, int y)
    {
        return (y & CellMask) * CellsPerAxis + (x & CellMask);
    }
}
