using UnityEngine;

/// <summary>
/// 카메라 가시 영역과 설정값으로 실제 스폰 사각형, 필요한 카메라 orthographic size,
/// 광석 월드 크기를 계산한다. 허브 카메라 줌과 런 시작 스폰 영역이 항상 같은 식을 쓰도록 한 곳에 모은다.
/// v4: 소량일 때는 카메라가 줌인되고, 수량이 늘어도 광석이 칸을 채워 "점"처럼 보이지 않게 월드 크기를 키운다.
/// </summary>
public static class SpawnAreaCalculator
{
    private const float MinFieldSize = 0.1f;
    private const float MinAspect = 0.1f;
    private const float MinClearanceSpace = 0.05f;
    private const float DefaultMinOrthoSize = 2.2f;
    private const float DefaultAreaPerOre = 4f;
    private const float DefaultOreCellFill = 0.8f;
    private const float DefaultMinOreScreenFraction = 0.02f;
    private const float DefaultMaxOreScreenFraction = 0.16f;

    /// <summary>
    /// 가시 영역(ortho size × aspect)에서 좌우 광석 1개 두께 여백과 상·하 HUD 클리어런스를 뺀 스폰 사각형.
    /// </summary>
    public static Rect GetSpawnArea(Vector2 cameraPosition, float orthographicSize, float aspect, MineConfigSO config)
    {
        float halfHeight = Mathf.Max(MinFieldSize, orthographicSize);
        float halfWidth = halfHeight * Mathf.Max(MinAspect, aspect);
        float edge = config != null ? config.SpawnEdgeMargin : 0f;
        float topRatio = config != null ? config.SpawnHudTopClearance : 0f;
        float bottomRatio = config != null ? config.SpawnHudBottomClearance : 0f;
        float viewHeight = halfHeight * 2f;
        float topInset = Mathf.Max(edge, viewHeight * topRatio);
        float bottomInset = Mathf.Max(edge, viewHeight * bottomRatio);
        float width = Mathf.Max(MinFieldSize, halfWidth * 2f - edge * 2f);
        float height = Mathf.Max(MinFieldSize, viewHeight - topInset - bottomInset);
        return new Rect(cameraPosition.x - halfWidth + edge, cameraPosition.y - halfHeight + bottomInset, width, height);
    }

    /// <summary>
    /// 스폰 수를 겹치지 않게 담고 맵 너비 확장을 반영하기 위해 필요한 카메라 orthographic size.
    /// v4: 기준 카메라보다 작은 orthographic size(줌인)도 허용해 초반 소량 광석을 크게 보여 준다.
    /// </summary>
    public static float GetRequiredOrthoSize(float baseOrthoSize, float aspect, MineConfigSO config, int spawnCount,
        float expansionWidth)
    {
        aspect = Mathf.Max(MinAspect, aspect);
        baseOrthoSize = Mathf.Max(MinFieldSize, baseOrthoSize);
        float minOrthoSize = config != null ? config.MinCameraOrthoSize : DefaultMinOrthoSize;
        float edge = config != null ? config.SpawnEdgeMargin : 0f;
        float topRatio = config != null ? config.SpawnHudTopClearance : 0f;
        float bottomRatio = config != null ? config.SpawnHudBottomClearance : 0f;
        float areaPerOre = config != null ? config.SpawnAreaPerOre : DefaultAreaPerOre;
        float clearanceRatio = Mathf.Clamp(topRatio + bottomRatio, 0f, 0.8f);

        // 기준 카메라에서 양옆 여백·상하 HUD 클리어런스를 뺀 필드 비율(가로/세로)만 기준으로 삼는다.
        float baseViewHeight = baseOrthoSize * 2f;
        float baseFieldWidth = Mathf.Max(MinFieldSize, baseOrthoSize * aspect * 2f - edge * 2f);
        float baseFieldHeight = Mathf.Max(MinFieldSize,
            baseViewHeight - Mathf.Max(edge, baseViewHeight * topRatio) - Mathf.Max(edge, baseViewHeight * bottomRatio));
        float fieldAspect = baseFieldWidth / baseFieldHeight;

        // 필요한 필드 면적만큼 키우거나 줄인다(기준 화면 면적을 하한으로 두지 않아 소량일 때 줌인된다).
        float neededArea = Mathf.Max(MinFieldSize, Mathf.Max(0, spawnCount) * areaPerOre);
        float fieldWidth = Mathf.Sqrt(neededArea * fieldAspect) + Mathf.Max(0f, expansionWidth);
        float fieldHeight = Mathf.Max(MinFieldSize, neededArea / Mathf.Max(MinFieldSize, fieldWidth));

        // 필드가 가시 영역 안에 들어오도록 필요한 ortho 크기(가로·세로 중 큰 쪽)
        float orthoForWidth = (fieldWidth + edge * 2f) / (2f * aspect);
        float orthoForHeight = fieldHeight / (2f * Mathf.Max(MinClearanceSpace, 1f - clearanceRatio));
        return Mathf.Max(minOrthoSize, Mathf.Max(orthoForWidth, orthoForHeight));
    }

    /// <summary>
    /// 카메라 orthographic size에 맞춘 광석 1개의 월드 크기(스프라이트 1유닛 기준 배율).
    /// 칸 크기만큼 채우되 초반에는 화면을 너무 덮지 않게 상한을 두고, 줌아웃 상태에서는 최소 화면 비율을 보장한다.
    /// </summary>
    public static float GetOreWorldScale(float orthographicSize, MineConfigSO config)
    {
        float cellSize = config != null ? Mathf.Sqrt(Mathf.Max(0.25f, config.SpawnAreaPerOre)) : 2f;
        float cellFill = config != null ? config.OreCellFill : DefaultOreCellFill;
        float minFraction = config != null ? config.MinOreScreenFraction : DefaultMinOreScreenFraction;
        float maxFraction = config != null ? config.MaxOreScreenFraction : DefaultMaxOreScreenFraction;
        minFraction = Mathf.Clamp(minFraction, 0f, 0.2f);
        maxFraction = Mathf.Max(minFraction, Mathf.Clamp(maxFraction, 0.01f, 0.4f));

        float viewHeight = Mathf.Max(MinFieldSize, orthographicSize) * 2f;
        float scale = cellSize * cellFill;
        scale = Mathf.Min(scale, viewHeight * maxFraction);
        scale = Mathf.Max(scale, viewHeight * minFraction);
        return Mathf.Max(0.05f, scale);
    }
}
