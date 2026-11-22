using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The gem pouch on the character screen: a place to set a gem aside, of any kind, without it being worn. One slot to
/// begin with; the Codex's Pouch page opens up to two more. It sits under the two gauntlet cards, its locked slots shown
/// shut. What's in it is carried between levels and saved like the sockets are; it counts for nothing while it's there.
/// </summary>
public partial class InventoryManager
{
    public const int MaxPouchSlots = 3;
    private const float PouchHeight = 86f, PouchSlotSize = 50f, PouchStep = 66f;

    private static readonly Color PouchBack = new Color32(0x23, 0x14, 0x1A, 0xFF);
    private static readonly Color PouchEdge = new Color32(0xC8, 0x3A, 0x26, 0xFF);

    private RectTransform _pouch;
    private CanvasGroup _pouchGroup;
    private TMP_Text _pouchTitle;
    private readonly List<GemPouchSlot> _pouchSlots = new List<GemPouchSlot>();

    /// <summary>How many gems it holds now.</summary>
    public static int PouchSize => Mathf.Clamp(1 + Mathf.RoundToInt(MetaCatalog.Amount(MetaCatalog.PageEffect.GemPouch)), 1, MaxPouchSlots);

    /// <summary>The panel on screen, so loose reward gems keep clear of it.</summary>
    public RectTransform PouchRect => _pouch;

    private void BuildPouch()
    {
        if (_pouch != null || _railSecondary == null) return;

        var go = new GameObject("Pouch", typeof(RectTransform), typeof(CanvasRenderer), typeof(SlantedPanel), typeof(CanvasGroup));
        _pouch = (RectTransform)go.transform;
        _pouch.SetParent(switchGauntletButton.transform, false);
        Place(_pouch, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(Slant * 0.6f, -CardHeight - 8f - PouchHeight * 0.5f), new Vector2(CardWidth, PouchHeight));
        _pouchGroup = go.GetComponent<CanvasGroup>();
        var back = go.GetComponent<SlantedPanel>();
        back.slant = Slant * PouchHeight / CardHeight;
        back.color = PouchBack;

        var edge = new GameObject("Edge", typeof(RectTransform), typeof(CanvasRenderer), typeof(SlantedPanel)).GetComponent<SlantedPanel>();
        edge.transform.SetParent(_pouch, false);
        Place(edge.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        edge.slant = back.slant;
        edge.stripWidth = 6f;
        edge.color = PouchEdge;
        edge.raycastTarget = false;

        _pouchTitle = MakeText(_pouch, "Title", 12f, 22f, TextAlignmentOptions.MidlineLeft, Cream);
        Place(_pouchTitle.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(92f, 40f));

        for (int i = 0; i < MaxPouchSlots; i++) _pouchSlots.Add(BuildPouchSlot(i));
        RefreshPouch();

        // The gear is loaded before this screen is first opened: what was in the pouch has been waiting for it.
        PersistentEquipment pack = PersistentEquipment.Instance;
        if (pack != null && pack.hasSavedData) FillPouch(pack);
    }

    private GemPouchSlot BuildPouchSlot(int index)
    {
        Vector2 at = new Vector2(CardWidth - 20f - (MaxPouchSlots - 1 - index) * PouchStep - PouchSlotSize * 0.5f, 0f);

        Image frame = MakeImage(_pouch, "Pouch Frame " + (index + 1), Color.white);
        frame.sprite = MetaUi.Sprite("slot");
        Place(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), at, Vector2.one * (PouchSlotSize + 10f));

        // Named a "Slot": a gem in it sits and fits as one in a socket does (DraggableGem.IsEquipped).
        Image well = MakeImage(_pouch, "Pouch Slot " + (index + 1), new Color(0f, 0f, 0f, 0f));
        well.raycastTarget = true;
        Place(well.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), at, Vector2.one * PouchSlotSize);
        var slot = well.gameObject.AddComponent<GemPouchSlot>();

        Image shut = MakeImage(_pouch, "Pouch Lock " + (index + 1), Color.white);
        shut.preserveAspect = true;
        Place(shut.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), at, Vector2.one * (PouchSlotSize - 6f));
        slot.Frame = frame;
        slot.Shut = shut;
        return slot;
    }

    // Opens the slots the Codex has paid for, and stands aside while a new gauntlet is being placed.
    private void RefreshPouch()
    {
        if (_pouch == null) return;
        _pouchTitle.text = MetaUi.L("Meta_Pouch");
        GauntletManager gauntlet = ManagerOf(primaryGauntlet);
        for (int i = 0; i < _pouchSlots.Count; i++)
        {
            GemPouchSlot slot = _pouchSlots[i];
            slot.Locked = i >= PouchSize;
            slot.Shut.sprite = gauntlet != null ? gauntlet.crossSprite : null;
            slot.Shut.enabled = slot.Locked && slot.Shut.sprite != null;
            slot.Frame.color = slot.Locked ? new Color(0.45f, 0.42f, 0.42f, 1f) : Color.white;
        }
        _pouchGroup.alpha = _isReplaceUIPending ? 0f : 1f;
        _pouchGroup.blocksRaycasts = !_isReplaceUIPending;
    }

    /// <summary>Puts a gem in the first free slot. False if there's none.</summary>
    public bool TryStash(DraggableGem gem)
    {
        BuildPouch();
        foreach (GemPouchSlot slot in _pouchSlots)
        {
            if (slot.Locked || slot.Gem != null) continue;
            slot.Hold(gem);
            return true;
        }
        return false;
    }

    // ---------------- Carried between levels, and saved
    private void StowPouch(PersistentEquipment pack)
    {
        pack.pouchGems.Clear();
        pack.pouchGemTiers.Clear();
        foreach (GemPouchSlot slot in _pouchSlots)
        {
            DraggableGem gem = slot.Gem;
            GameObject prefab = gem != null ? pack.FindPrefabForGemData(gem.LinkedGemData) : null;
            if (prefab == null) continue;
            pack.pouchGems.Add(prefab);
            pack.pouchGemTiers.Add(gem.Tier);
        }
    }

    public void SavePouch(PersistentEquipment pack)
    {
        if (_pouch != null) StowPouch(pack); // never opened this level: what was carried in is still right
    }

    private void RestorePouch(PersistentEquipment pack)
    {
        if (_pouch != null) FillPouch(pack); // otherwise when it's built
    }

    private void FillPouch(PersistentEquipment pack)
    {
        foreach (GemPouchSlot slot in _pouchSlots)
        {
            DraggableGem old = slot.Gem;
            if (old == null) continue;
            old.transform.SetParent(null, false);
            Destroy(old.gameObject);
        }
        for (int i = 0; i < pack.pouchGems.Count && i < _pouchSlots.Count; i++)
        {
            if (pack.pouchGems[i] == null) continue;
            DraggableGem gem = Instantiate(pack.pouchGems[i], _pouchSlots[i].transform).GetComponent<DraggableGem>();
            if (gem == null) continue;
            if (i < pack.pouchGemTiers.Count) gem.Tier = pack.pouchGemTiers[i];
            _pouchSlots[i].Hold(gem);
        }
    }
}

/// <summary>One place in the gem pouch: takes a gem of any kind, if it's open and empty, or merges one into its own.</summary>
public class GemPouchSlot : MonoBehaviour, IDropHandler
{
    [System.NonSerialized] public bool Locked;
    [System.NonSerialized] public Image Frame, Shut;

    public DraggableGem Gem
    {
        get
        {
            foreach (Transform child in transform)
                if (child.TryGetComponent(out DraggableGem gem)) return gem;
            return null;
        }
    }

    public void OnDrop(PointerEventData eventData)
    {
        DraggableGem gem = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<DraggableGem>() : null;
        if (gem == null) return;

        RewardMenuManager reward = RewardMenuManager.Instance;
        bool rewardMode = reward != null && reward.IsRewardModeActive();
        if (rewardMode && !reward.CanDragGem(gem)) return;

        DraggableGem held = Gem;
        if (Locked || (held != null && held != gem))
        {
            if (!Locked && GemCrafting.TryMergeDropped(held, gem)) return;
            FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Error");
            return;
        }

        gem.parentAfterDrag = transform;
        FMODUnity.RuntimeManager.PlayOneShot("event:/Gems/Gem_Socket");
        ((RectTransform)gem.transform).sizeDelta = ((RectTransform)transform).rect.size;
        if (rewardMode) reward.OnGemSlotted(gem); // setting a reward aside is taking it
    }

    /// <summary>Puts a gem straight in (no drag under way).</summary>
    public void Hold(DraggableGem gem)
    {
        gem.parentAfterDrag = transform;
        gem.transform.SetParent(transform, false);
        gem.transform.localPosition = Vector3.zero;
        gem.transform.localScale = Vector3.one;
        ((RectTransform)gem.transform).sizeDelta = ((RectTransform)transform).sizeDelta;
    }
}
