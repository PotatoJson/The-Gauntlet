using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Its own file: Unity can only keep a component in a prefab when its class is in a file of the same name.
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
