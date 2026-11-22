using UnityEngine;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;

/// <summary>
/// Swaps a TMP_Text font based on the active locale using an Asset Table.
/// Add to any GameObject with a TMP_Text that needs locale-specific fonts (e.g., CJK).
/// </summary>
[AddComponentMenu("Localization/Asset/Localized Font Asset")]
public class LocalizedFontAsset : LocalizedAssetBehaviour<TMP_FontAsset, LocalizedTmpFont>
{
    /// <summary>The swap, for text made in code (or an unlinked one in a prefab): to whatever UIFonts says this language uses.</summary>
    public static void Add(TMP_Text text)
    {
        if (!text.TryGetComponent(out LocalizedFontAsset _))
            text.gameObject.AddComponent<LocalizedFontAsset>().AssetReference = new LocalizedTmpFont { TableReference = "UIFonts", TableEntryReference = "MainFont" };
    }

    protected override void UpdateAsset(TMP_FontAsset font)
    {
        var tmp = GetComponent<TMP_Text>();
        if (tmp != null)
        {
            tmp.font = font;
        }
    }
}
