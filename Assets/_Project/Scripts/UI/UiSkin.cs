using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v4 UI 스킨 키트(9-slice 패널·버튼 4종·아이콘 8종) 공용 헬퍼.
/// 에디터 All-in-One 툴이 씬을 구성할 때 한 번 연결하고, 런타임에서는 PickaxeView가
/// [레벨업]↔[진화!] 버튼 스프라이트를 바꿀 때만 같은 헬퍼를 다시 쓴다.
///
/// 9-slice 좌표(원본 1024×1024 PNG, 좌상단 원점 픽셀 — work/minemine-v4-unity-staging/ui/ui_9slice.json):
/// - ui_panel_frame.png
///     content_rect_xyxy [40, 179, 984, 844] (944×665), border(L,B,R,T) = 230, 220, 230, 220
///     (전체 캔버스 rect 기준 border = 270, 400, 270, 399)
/// - ui_button_primary.png / ui_button_secondary.png / ui_button_evolve.png
///     content_rect_xyxy [40, 306, 984, 718] (944×412), border(L,B,R,T) = 112, 118, 113, 118
///     (전체 캔버스 rect 기준 border = 152, 424, 153, 424)
/// 에디터 툴은 Sprite rect를 content_rect(Unity 원점 = 좌하단: y = 1024 - y2)로 잘라 저장하므로
/// 여기서의 두께는 원본 픽셀 기준 border × (artHeight / content 높이)로 줄어든다.
/// </summary>
public static class UiSkin
{
    /// <summary>ui_panel_frame content_rect 높이(px).</summary>
    public const float PanelNativeHeight = 665f;

    /// <summary>ui_button_* content_rect 높이(px).</summary>
    public const float ButtonNativeHeight = 412f;

    // 9-slice 패널: artHeight는 "원본 665px 아트를 몇 UI 높이로 그리는 것으로 볼지"다.
    // 작을수록 테두리가 얇아진다(예: 150 → 세로 테두리 220*150/665 ≈ 50px).
    public static bool ApplyPanel(Image image, Sprite sprite, float artHeight = PanelNativeHeight)
    {
        return ApplySliced(image, sprite, artHeight / PanelNativeHeight);
    }

    // 9-slice 버튼: artHeight는 버튼의 실제 높이를 넘기면 된다(예: 64px 버튼 → 세로 테두리 ≈ 18px).
    public static bool ApplyButton(Image image, Sprite sprite, float artHeight = ButtonNativeHeight)
    {
        return ApplySliced(image, sprite, artHeight / ButtonNativeHeight);
    }

    // 아이콘(icon_* 8종)은 9-slice 없이 비율 유지(Simple + preserveAspect)로 그린다.
    public static bool ApplyIcon(Image image, Sprite sprite)
    {
        if (image == null || sprite == null)
        {
            return false;
        }

        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
        return true;
    }

    private static bool ApplySliced(Image image, Sprite sprite, float scale)
    {
        if (image == null || sprite == null)
        {
            return false;
        }

        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        // uGUI의 border 두께 = border(px) / (sprite.ppu / 100 * pixelsPerUnitMultiplier)
        // → 원하는 두께 border(px) * scale 이 되도록 배율을 역산한다.
        float ppu = sprite.pixelsPerUnit > 0.01f ? sprite.pixelsPerUnit : 100f;
        image.pixelsPerUnitMultiplier = 100f / (ppu * Mathf.Max(0.01f, scale));
        return true;
    }
}
