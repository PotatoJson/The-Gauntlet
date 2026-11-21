using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// An in-run screen (the shrine, the peddler): an obsidian frame with a skull at each corner, a gold title, and its
/// choices laid out on stone altars that catch fire when chosen. Pauses the run like the hub's screens do.
/// </summary>
public abstract class HellScreen : MetaScreen
{
    protected static readonly Color Ember = new Color(1f, 0.55f, 0.25f);
    protected static readonly Color Ash = new Color(0.62f, 0.55f, 0.52f);

    protected TMP_Text Title, Sub, Hint;

    protected class Altar
    {
        public Image Plate, Icon;
        public TMP_Text Name, Body, Foot;
        public Button Button;
    }

    protected sealed override void Build()
    {
        Title = MetaUi.Text("Title", Panel, new Vector2(0, Panel.sizeDelta.y * 0.5f - 95f), new Vector2(Panel.sizeDelta.x - 300f, 70), 52, TextAlignmentOptions.Center);
        Title.color = MetaUi.Gold;
        Sub = MetaUi.Text("Sub", Panel, new Vector2(0, Panel.sizeDelta.y * 0.5f - 150f), new Vector2(Panel.sizeDelta.x - 260f, 40), 24, TextAlignmentOptions.Center);
        Sub.color = MetaUi.Parchment;
        Hint = MetaUi.Text("Hint", Panel, new Vector2(0, -Panel.sizeDelta.y * 0.5f + 175f), new Vector2(Panel.sizeDelta.x - 260f, 36), 22, TextAlignmentOptions.Center);
        Hint.color = Ash;
        BuildContents();
    }

    protected abstract void BuildContents();

    protected static Altar MakeAltar(Transform parent, Vector2 pos, Vector2 size)
    {
        var a = new Altar();
        a.Plate = MetaUi.Image("Altar", parent, MetaUi.Sprite("altar"), size);
        a.Plate.rectTransform.anchoredPosition = pos;
        a.Plate.raycastTarget = true;
        if (a.Plate.sprite == null) a.Plate.color = new Color(0.15f, 0.1f, 0.1f);
        a.Button = a.Plate.gameObject.AddComponent<Button>();
        a.Button.targetGraphic = a.Plate;
        ColorBlock c = a.Button.colors;
        c.highlightedColor = new Color(1f, 0.9f, 0.85f);
        c.selectedColor = Color.white;
        c.disabledColor = new Color(0.55f, 0.5f, 0.5f, 1f);
        a.Button.colors = c;

        float top = size.y * 0.5f;
        a.Icon = MetaUi.Image("Icon", a.Plate.transform, null, new Vector2(104, 104));
        a.Icon.rectTransform.anchoredPosition = new Vector2(0, top - 85f);
        a.Icon.preserveAspect = true;
        a.Name = MetaUi.Text("Name", a.Plate.transform, new Vector2(0, top - 170f), new Vector2(size.x - 28f, 56), 26, TextAlignmentOptions.Center);
        a.Name.color = MetaUi.Gold;
        a.Body = MetaUi.Text("Body", a.Plate.transform, new Vector2(0, top - 270f), new Vector2(size.x - 34f, 130), 19, TextAlignmentOptions.Top);
        a.Body.color = MetaUi.Parchment;
        a.Foot = MetaUi.Text("Foot", a.Plate.transform, new Vector2(0, -top + 42f), new Vector2(size.x - 24f, 40), 24, TextAlignmentOptions.Center);
        a.Foot.color = MetaUi.Parchment;
        return a;
    }

    /// <summary>Chosen altars burn; the one under the pointer swells a little.</summary>
    protected static void Light(Altar a, bool chosen, bool hovered)
    {
        a.Plate.sprite = MetaUi.Sprite(chosen ? "altar_lit" : "altar") ?? a.Plate.sprite;
        a.Plate.rectTransform.localScale = Vector3.one * (chosen ? 1.04f : hovered ? 1.025f : 1f);
    }
}
