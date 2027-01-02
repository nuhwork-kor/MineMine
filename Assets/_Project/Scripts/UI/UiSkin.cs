using UnityEngine;
using UnityEngine.UI;

// 도트 프레임은 그림 전체를 사용하므로 실제 스프라이트 높이를 기준으로 테두리만 확대한다.
public static class UiSkin
{
    public static bool ApplyPanel(Image image, Sprite sprite, float artHeight = 64f)
    {
        return ApplySliced(image, sprite, Mathf.Clamp(artHeight / 64f, 0.5f, 1.5f));
    }

    public static bool ApplyButton(Image image, Sprite sprite, float artHeight = 48f)
    {
        return ApplySliced(image, sprite, Mathf.Clamp(artHeight / 48f, 0.5f, 1.5f));
    }

    // 채움 비율로 앵커를 움직여 양끝 9분할 장식이 게이지 중간에서 잘리지 않게 한다.
    public static void SetGauge(Image image, float fraction)
    {
        if (image == null)
        {
            return;
        }

        float value = Mathf.Clamp01(fraction);
        if (image.type == Image.Type.Filled)
        {
            image.fillAmount = value;
            return;
        }

        Vector2 anchor = new Vector2(value, 1f);
        if (image.rectTransform.anchorMax != anchor)
        {
            image.rectTransform.anchorMax = anchor;
        }

        image.enabled = value > 0f;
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

    public static bool ApplySliced(Image image, Sprite sprite, float scale = 1f)
    {
        if (image == null || sprite == null)
        {
            return false;
        }

        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.preserveAspect = false;
        image.color = Color.white;
        // uGUI의 border 두께 = border(px) / (sprite.ppu / 100 * pixelsPerUnitMultiplier)
        // → 원하는 두께 border(px) * scale 이 되도록 배율을 역산한다.
        float ppu = sprite.pixelsPerUnit > 0.01f ? sprite.pixelsPerUnit : 100f;
        image.pixelsPerUnitMultiplier = 100f / (ppu * Mathf.Max(0.01f, scale));
        return true;
    }
}
