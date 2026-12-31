using UnityEngine;

/// <summary>
/// 카메라 가시 영역과 설정값으로 실제 스폰 사각형과 필요한 카메라 orthographic size를 계산한다.
/// 허브 카메라 줌아웃과 런 시작 시 스폰 영역이 항상 같은 식을 쓰도록 계산을 이 한 곳에 모은다.
/// </summary>
public static class SpawnAreaCalculator
{
    private const float MinFieldSize = 0.1f;
    private const float MinAspect = 0.1f;
    private const float MinClearanceSpace = 0.05f;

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
    /// 기준 ortho 크기의 화면 필드를 출발점으로 삼아 면적(스폰 수 × 광석 1개당 목표 면적)만큼 키운다.
    /// </summary>
    public static float GetRequiredOrthoSize(float baseOrthoSize, float aspect, MineConfigSO config, int spawnCount,
        float expansionWidth)
    {
        aspect = Mathf.Max(MinAspect, aspect);
        baseOrthoSize = Mathf.Max(MinFieldSize, baseOrthoSize);
        float edge = config != null ? config.SpawnEdgeMargin : 0f;
        float topRatio = config != null ? config.SpawnHudTopClearance : 0f;
        float bottomRatio = config != null ? config.SpawnHudBottomClearance : 0f;
        float areaPerOre = config != null ? config.SpawnAreaPerOre : 4f;
        float clearanceRatio = Mathf.Clamp(topRatio + bottomRatio, 0f, 0.8f);

        // 기준 화면에서 양옆 여백·상하 HUD 클리어런스를 뺀 필드 크기
        float baseViewHeight = baseOrthoSize * 2f;
        float baseFieldWidth = Mathf.Max(MinFieldSize, baseOrthoSize * aspect * 2f - edge * 2f);
        float baseFieldHeight = Mathf.Max(MinFieldSize,
            baseViewHeight - Mathf.Max(edge, baseViewHeight * topRatio) - Mathf.Max(edge, baseViewHeight * bottomRatio));
        float baseFieldArea = baseFieldWidth * baseFieldHeight;

        // 필요한 필드 면적. 기준 화면보다 작을 때는 기준 화면을 그대로 쓴다(처음 4개도 화면을 채우도록).
        float neededArea = Mathf.Max(baseFieldArea, Mathf.Max(0, spawnCount) * areaPerOre);
        float fieldAspect = baseFieldWidth / baseFieldHeight;
        float fieldWidth = Mathf.Sqrt(neededArea * fieldAspect) + Mathf.Max(0f, expansionWidth);
        float fieldHeight = Mathf.Max(baseFieldHeight, neededArea / Mathf.Max(MinFieldSize, fieldWidth));

        // 필드가 가시 영역 안에 들어오도록 필요한 ortho 크기(가로·세로 중 큰 쪽)
        float orthoForWidth = (fieldWidth + edge * 2f) / (2f * aspect);
        float orthoForHeight = fieldHeight / (2f * Mathf.Max(MinClearanceSpace, 1f - clearanceRatio));
        return Mathf.Max(baseOrthoSize, Mathf.Max(orthoForWidth, orthoForHeight));
    }
}
