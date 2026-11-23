using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The gem card's look: the dark iron frame of the hell screens, the gem in a slot of its own, its name, tier and kind beside
/// it, and under an ember line the whole description, which shrinks before it would ever spill out. Built over the scene's
/// own card, so whatever fills that in (this screen, the reward board) fills this in. Baked into the Canvas prefab with the
/// rest of the screen (Tools > UI > Bake Character Screen); where it hasn't been, it's built here at runtime.
/// </summary>
public partial class InventoryManager
{
    private static readonly Color CardName = new Color32(0xF6, 0xE2, 0xB8, 0xFF);
    private static readonly Color CardWords = new Color32(0xE2, 0xD3, 0xC2, 0xFF);
    private static readonly Color CardEmber = new Color32(0xD8, 0x3C, 0x24, 0xFF);
    private const float CardPad = 38f, CardIcon = 84f;

    private RectTransform _cardFrame, _cardLine;

    private void BuildGemCard()
    {
        if (_cardFrame != null || descriptionBoxAnchor == null || detailNameText == null) return;
        Transform baked = descriptionBoxAnchor.transform.Find("Icon Frame");
        if (baked != null)
        {
            _cardFrame = (RectTransform)baked;
            _cardLine = (RectTransform)descriptionBoxAnchor.transform.Find("Ember Line");
            return;
        }

        Image back = descriptionBoxAnchor.GetComponent<Image>();
        if (back != null)
        {
            back.sprite = MetaUi.Sprite("hell_frame") ?? back.sprite;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 1.9f;
            back.color = Color.white;
            back.raycastTarget = false;
        }

        Image frame = MakeImage(descriptionBoxAnchor.transform, "Icon Frame", Color.white);
        frame.sprite = MetaUi.Sprite("slot");
        _cardFrame = frame.rectTransform;
        if (detailIcon != null) detailIcon.transform.SetAsLastSibling(); // the gem in front of its frame

        _cardLine = MakeImage(descriptionBoxAnchor.transform, "Ember Line", CardEmber).rectTransform;

        Style(detailNameText, 18f, 34f, TextAlignmentOptions.MidlineLeft, CardName, TextWrappingModes.Normal);
        Style(detailTierText, 13f, 20f, TextAlignmentOptions.TopLeft, CardWords, TextWrappingModes.NoWrap);
        Style(detailDescriptionText, 16f, 25f, TextAlignmentOptions.TopLeft, CardWords, TextWrappingModes.Normal);
        PlaceDescriptionCard(); // where it stands in game, so the baked card looks right in the editor too
    }

    private static void Style(TMP_Text text, float min, float max, TextAlignmentOptions align, Color color, TextWrappingModes wrap)
    {
        if (text == null) return;
        text.enableAutoSizing = true;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
        text.alignment = align;
        text.color = color;
        text.textWrappingMode = wrap;
        text.overflowMode = TextOverflowModes.Truncate;
        text.margin = Vector4.zero;
        text.raycastTarget = false;
    }

    // Lying down on the reward board, standing up beside the hand: everything's set out from its top left corner.
    private void LayOutGemCard()
    {
        if (_cardFrame == null) return;
        Vector2 size = ((RectTransform)descriptionBoxAnchor.transform).sizeDelta;
        float inner = size.x - CardPad * 2f, line;

        if (size.y > size.x)
        {
            float x = (size.x - CardIcon) * 0.5f;
            FromTop(_cardFrame, x, CardPad, CardIcon, CardIcon);
            if (detailIcon != null) FromTop(detailIcon.rectTransform, x + 12f, CardPad + 12f, CardIcon - 24f, CardIcon - 24f);
            FromTop(detailNameText.rectTransform, CardPad - 8f, CardPad + CardIcon + 6f, inner + 16f, 60f);
            if (detailTierText != null) FromTop(detailTierText.rectTransform, CardPad - 12f, CardPad + CardIcon + 70f, inner + 24f, 26f);
            line = CardPad + CardIcon + 104f;
        }
        else
        {
            float beside = CardPad + CardIcon + 16f, width = size.x - beside - CardPad;
            FromTop(_cardFrame, CardPad, CardPad - 4f, CardIcon, CardIcon);
            if (detailIcon != null) FromTop(detailIcon.rectTransform, CardPad + 12f, CardPad + 8f, CardIcon - 24f, CardIcon - 24f);
            FromTop(detailNameText.rectTransform, beside, CardPad - 4f, width, 52f);
            if (detailTierText != null) FromTop(detailTierText.rectTransform, beside, CardPad + 50f, width, 28f);
            line = CardPad + CardIcon + 8f;
        }
        bool standing = size.y > size.x;
        detailNameText.alignment = standing ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        if (detailTierText != null) detailTierText.alignment = standing ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft;
        FromTop(_cardLine, CardPad, line, inner, 4f);
        FromTop(detailDescriptionText.rectTransform, CardPad - 4f, line + 16f, inner + 8f, size.y - line - 16f - CardPad + 8f);
    }

    private static void FromTop(RectTransform rect, float x, float y, float width, float height)
    {
        Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, height));
    }
}
