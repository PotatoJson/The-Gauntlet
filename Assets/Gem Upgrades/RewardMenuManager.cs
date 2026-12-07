using DG.Tweening;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Localization;

public class RewardMenuManager : MonoBehaviour
{
    private static RewardMenuManager _instance;
    public static RewardMenuManager Instance
    {
        get
        {
            if (_instance == null)
                _instance = FindFirstObjectByType<RewardMenuManager>(FindObjectsInactive.Include);
            return _instance;
        }
    }

    [Header("Localized Strings")]
    public LocalizedString warningDiscardOverflowString;
    public LocalizedString warningConfirmSelectionString;
    public LocalizedString warningLeaveNoRewardString;

    [Header("Screen Configuration")]
    [SerializeField] private GameObject characterScreenRoot;
    [SerializeField] public RectTransform mainPaperPlate;     // Drag the brown center background plate here
    [SerializeField] private RectTransform titleBannerHolder;  // Drag the top Title/Banner container here
    [SerializeField] private RectTransform switchGauntletBtn;  // Drag the upper right swap button here

    [Header("Reward Processing Pool")]
    [SerializeField] private Transform gemSpawnAreaRoot;      // Drag the parent Canvas container where gems can float freely
    [SerializeField] public List<GameObject> allGemPrefabs;

    [Header("Description Box Anchor Panel")]
    [SerializeField] private CanvasGroup descriptionPanelGroup; // Drag your new bottom-right anchor group here
    [SerializeField] private TMP_Text rewardNameText;
    [SerializeField] private TMP_Text rewardDescText;
    [SerializeField] private Image rewardIcon;

    [Header("Warning Panels")]
    [SerializeField] private GameObject warningPanel;
    [SerializeField] private GameObject warningCancelButton;
    [SerializeField] private TMP_Text warningBodyText;

    [Header("Cleanup References")]
    [SerializeField] private GameObject expBarRoot;
    [SerializeField] private InputActionReference lookAction;

    private GameObject _lastSelectedReward;
    private bool _isWarningActive = false;
    private DraggableGem _currentlySlottedGem;
    private bool _isOverflowMode = false;
    private bool _isCurrentlyRewardPhase = false;
    private bool _isClosing = false;

    private List<DraggableGem> _activeRewardGems = new List<DraggableGem>();

    private void Awake()
    {
        if (_instance == null) _instance = this;
        if (descriptionPanelGroup != null) descriptionPanelGroup.alpha = 0f; // Keep hidden until hover
    }

    public bool IsRewardModeActive()
    {
        return characterScreenRoot != null && characterScreenRoot.activeSelf && _isCurrentlyRewardPhase;
    }

    public bool CanDragGem(DraggableGem gem)
    {
        if (_isOverflowMode) return true;
        if (!_activeRewardGems.Contains(gem)) return true;
        return _currentlySlottedGem == null || _currentlySlottedGem == gem;
    }

    public bool IsActiveRewardGem(DraggableGem gem) => _activeRewardGems.Contains(gem);

    /// <summary>True once the player has taken a reward gem (slotted it or merged it). Returning it clears this again.</summary>
    public bool RewardClaimed => _currentlySlottedGem != null;

    /// <summary>
    /// A reward was merged into a gem the player already owns instead of being slotted. That is the pick for
    /// this level-up: the other rewards lock, and the merged-into gem stands in for the "chosen" gem.
    /// </summary>
    public void OnGemMergedFromReward(DraggableGem consumed, DraggableGem kept)
    {
        if (!_activeRewardGems.Remove(consumed)) return;
        if (_isOverflowMode) return;

        _currentlySlottedGem = kept;
        UpdateGemInteractability(false);
    }

    /// <summary>
    /// A gem is about to be destroyed by a merge. If it was the gem standing in as this level-up's pick, the pick
    /// moves to the gem that absorbed it. Without this the pick reads as null once the gem is destroyed, so the
    /// reward looks unclaimed and the other rewards unlock again.
    /// </summary>
    public void OnGemConsumedByMerge(DraggableGem consumed, DraggableGem kept)
    {
        _activeRewardGems.Remove(consumed);
        if (_currentlySlottedGem == consumed) _currentlySlottedGem = kept;
    }

    public void OnGemSlotted(DraggableGem gem)
    {
        if (!_activeRewardGems.Contains(gem)) return;
        _currentlySlottedGem = gem;
        if (_infusionHint && IsInfusion(gem.gameObject)) KeyHints.Tick(0);
        UpdateGemInteractability(false);
    }

    public void OnGemReturned(DraggableGem gem)
    {
        if (!_activeRewardGems.Contains(gem)) return;

        if (_currentlySlottedGem == gem)
        {
            _currentlySlottedGem = null;
            UpdateGemInteractability(true);
        }
    }

    private void UpdateGemInteractability(bool isInteractable)
    {
        if (_isOverflowMode) return;

        foreach (DraggableGem gem in _activeRewardGems)
        {
            if (gem == null) continue;

            // Don't dim the gem we just chose!
            if (gem == _currentlySlottedGem) continue;

            Button btn = gem.GetComponent<Button>();
            if (btn != null) btn.interactable = isInteractable;

            CanvasGroup cg = gem.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = isInteractable ? 1f : 0.4f;
        }
    }

    private int _lastOpenFrame = -1;

    public void OpenRewardMenu()
    {
        // The level-up button reaches this twice in one click (its UnityEvent AND a direct call in
        // ProgressBarCircle). The duplicate used to just throw away the first set of gems; with animated arrivals it
        // left the first gem's summoning effect playing over nothing. One open per frame.
        if (_lastOpenFrame == Time.frameCount) return;
        _lastOpenFrame = Time.frameCount;

        _isCurrentlyRewardPhase = true; // Set flag
        _isOverflowMode = false;
        SetupMenuExecution();
        GenerateScatterRewards(_forcedRewards != null ? 3 : 3 + AccessoryEffects.ExtraStatGems()); // the Bookmark adds gems
    }

    public void OpenOverflowMenu(List<GameObject> overflowGemPrefabs)
    {
        _isCurrentlyRewardPhase = true;
        _isOverflowMode = true;
        SetupMenuExecution();

        foreach (Transform child in gemSpawnAreaRoot) { child.DOKill(); Destroy(child.gameObject); }

        List<Button> spawnedButtons = new List<Button>();
        GameObject firstSpawnedGem = null;

        foreach (GameObject gemPrefab in overflowGemPrefabs)
        {
            GameObject spawnedGem = SpawnAndScatterGem(gemPrefab);
            if (firstSpawnedGem == null) firstSpawnedGem = spawnedGem;

            Button btn = spawnedGem.GetComponent<Button>();
            if (btn != null) spawnedButtons.Add(btn);
        }

        TrapControllerFocus(spawnedButtons);
        InitializeFocusState(firstSpawnedGem);
    }

    private void SetupMenuExecution()
    {
        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // This menu used to leave the Player map fully enabled and rely on timeScale alone, so
        // clicks meant for the reward gems still reached PlayerCombat and were played out the
        // moment time resumed.
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.Suspend(this);

        if (lookAction != null) lookAction.action.Disable();

        GauntletScreenFx.Open(characterScreenRoot);
        if (expBarRoot != null) expBarRoot.SetActive(false);
        if (warningPanel != null) warningPanel.SetActive(false);
        if (descriptionPanelGroup != null) descriptionPanelGroup.alpha = 0f;

        if (gemSpawnAreaRoot != null && gemSpawnAreaRoot.TryGetComponent<Image>(out var bgImage))
        {
            bgImage.raycastTarget = true;
        }

        _isWarningActive = false;
        _currentlySlottedGem = null;
        _activeRewardGems.Clear();

        if (warningBodyText != null)
        {
            warningBodyText.text = _isOverflowMode 
                ? warningDiscardOverflowString.GetLocalizedString() 
                : warningLeaveNoRewardString.GetLocalizedString();
        }
    }

    private List<GameObject> _forcedRewards;
    private GameObject _forcedUpgrade;
    private int _forcedTier;

    /// <summary>The next reward menu offers exactly these gem prefabs (once) instead of a random pick. Used by the
    /// tutorial and the skill gem rewards; <paramref name="upgraded"/>, if offered, arrives at <paramref name="tier"/>.</summary>
    public void SetNextRewards(IEnumerable<GameObject> gems, GameObject upgraded = null, int tier = 0)
    {
        _forcedRewards = gems != null ? new List<GameObject>(gems) : null;
        _forcedUpgrade = upgraded;
        _forcedTier = tier;
    }

    private void GenerateScatterRewards(int count)
    {
        foreach (Transform child in gemSpawnAreaRoot) { child.DOKill(); Destroy(child.gameObject); }

        List<GameObject> chosenGems = new List<GameObject>();
        GameObject upgrade = _forcedUpgrade;
        int upgradeTier = _forcedTier;
        _forcedUpgrade = null;

        if (_forcedRewards != null && _forcedRewards.Count > 0)
        {
            // A scripted reward (the tutorial): exactly these gems, this once. Duplicates are allowed,
            // which is what lets the tutorial teach merging.
            chosenGems.AddRange(_forcedRewards);
            _forcedRewards = null;
        }
        else
        {
            int maxRewards = Mathf.Min(count, allGemPrefabs.Count);

            while (chosenGems.Count < maxRewards)
            {
                GameObject randomGem = allGemPrefabs[Random.Range(0, allGemPrefabs.Count)];
                if (!chosenGems.Contains(randomGem)) chosenGems.Add(randomGem);
            }

            GameObject infusion = AccessoryEffects.PickInfusion(out int sigilTier) ?? InfusionGems.Roll(InfusionGems.RewardChance);
            if (infusion != null && chosenGems.Count > 0)
            {
                chosenGems[chosenGems.Count - 1] = infusion;
                if (sigilTier > 1) { upgrade = infusion; upgradeTier = sigilTier; }
            }
        }

        TeachInfusion(chosenGems);

        List<Button> spawnedButtons = new List<Button>();
        GameObject firstSpawnedGem = null;
        List<GameObject> gemsForAnimation = new List<GameObject>(); // --- HOOK FOR DROPS ---

        foreach (GameObject gemPrefab in chosenGems)
        {
            GameObject spawnedGem = SpawnAndScatterGem(gemPrefab);
            if (firstSpawnedGem == null) firstSpawnedGem = spawnedGem;
            if (gemPrefab == upgrade && upgradeTier > 1)
            {
                spawnedGem.GetComponent<DraggableGem>().Tier = upgradeTier;
                upgrade = null;
            }

            gemsForAnimation.Add(spawnedGem); // Add to sequence trackers

            Button btn = spawnedGem.GetComponent<Button>();
            if (btn != null) spawnedButtons.Add(btn);
        }

        if (InventoryManager.Instance != null)
        {
            // Hellbent arrival: the gems are summoned one at a time out of collapsing rings of fire.
            HellGemSpawnFx.Play(gemsForAnimation, gemSpawnAreaRoot, mainPaperPlate);
        }


        TrapControllerFocus(spawnedButtons);
        InitializeFocusState(firstSpawnedGem);
    }

    // The first reward ever to hold an infusion gem says where it goes: nothing else tells the player what the socket
    // on a gauntlet's wrist is for. Low on the screen while this menu is up, ticked once one is socketed.
    private const string InfusionTaught = "InfusionTaught";
    private bool _infusionHint;

    private void TeachInfusion(List<GameObject> gems)
    {
        if (!KeyHints.Enabled || MetaProgress.Flag(InfusionTaught) || !gems.Exists(IsInfusion)) return;
        MetaProgress.SetFlag(InfusionTaught);
        _infusionHint = true;
        KeyHints.Show(new KeyHints.Row { Action = null, Label = MetaUi.L("Meta_Infusion_Hint") });
    }

    private static bool IsInfusion(GameObject prefab)
    {
        DraggableGem gem = prefab != null ? prefab.GetComponentInChildren<DraggableGem>(true) : null;
        return gem != null && gem.LinkedGemData is StatGemData stat && stat.IsInfusion;
    }

    private GameObject SpawnAndScatterGem(GameObject prefab)
    {
        GameObject spawnedGem = Instantiate(prefab, gemSpawnAreaRoot);
        DraggableGem dragScript = spawnedGem.GetComponent<DraggableGem>();
        if (dragScript != null)
        {
            dragScript.enabled = true;
            _activeRewardGems.Add(dragScript); 
        }

        // Configure standard event functions dynamically
        Button btn = spawnedGem.GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                if (Gamepad.current != null && Gamepad.current.wasUpdatedThisFrame && CanDragGem(dragScript) && GemPopupMenu.Instance != null)
                {
                    GemPopupMenu.Instance.OpenMenu(dragScript, spawnedGem.GetComponent<RectTransform>());
                }
            });
        }

        EventTrigger trigger = spawnedGem.GetComponent<EventTrigger>();
        if (trigger == null) trigger = spawnedGem.AddComponent<EventTrigger>();
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener((data) => { UpdateSmallDescription(spawnedGem); });
        trigger.triggers.Add(entry);

        // --- EXCLUSIVE DROP SHIELD MATH ---
        RectTransform gemRect = spawnedGem.GetComponent<RectTransform>();
        Vector2 safePosition = CalculateSafeScatterPoint(gemRect);
        gemRect.anchoredPosition = safePosition;

        return spawnedGem;
    }

    public Vector2 CalculateSafeScatterPoint(RectTransform gemRect)
    {
        RectTransform spawnAreaCanvas = gemSpawnAreaRoot.GetComponent<RectTransform>();

        // Keep the whole gem (not just its centre) clear of the UI.
        Vector2 half = gemRect.rect.size * 0.5f;
        float pad = 25f;
        Vector2 clear = half + new Vector2(pad, pad);

        // The Graphic-based bounds cover the art that is really on screen (the gauntlet hand is far
        // bigger than its 100x100 root rect).
        List<Rect> blockers = new List<Rect>();
        AddBlocker(blockers, switchGauntletBtn, spawnAreaCanvas);
        AddBlocker(blockers, descriptionPanelGroup != null ? descriptionPanelGroup.GetComponent<RectTransform>() : null, spawnAreaCanvas);
        if (InventoryManager.Instance != null)
        {
            AddBlocker(blockers, InventoryManager.Instance.primaryGauntlet.GetComponent<RectTransform>(), spawnAreaCanvas);
            AddBlocker(blockers, InventoryManager.Instance.secondaryGauntlet.GetComponent<RectTransform>(), spawnAreaCanvas);
            AddBlocker(blockers, InventoryManager.Instance.PouchRect, spawnAreaCanvas);
        }

        // Banner sits across the top, so everything above its lower edge is off limits (also covers Return/Swap).
        float maxY = float.MaxValue;
        List<Rect> banner = new List<Rect>();
        AddBlocker(banner, titleBannerHolder, spawnAreaCanvas);
        if (banner.Count > 0) maxY = banner[0].yMin - clear.y;

        float halfWidth = (mainPaperPlate.rect.width / 2f) - 60f;
        float halfHeight = (mainPaperPlate.rect.height / 2f) - 60f;

        Vector2 best = new Vector2(Random.Range(-150, -50), Random.Range(-100, 100));
        for (int attempt = 0; attempt < 120; attempt++)
        {
            Vector3 worldPoint = mainPaperPlate.TransformPoint(new Vector3(Random.Range(-halfWidth, halfWidth), Random.Range(-halfHeight, halfHeight), 0));
            Vector2 p = spawnAreaCanvas.InverseTransformPoint(worldPoint);

            if (p.y > maxY) continue;

            bool blocked = false;
            foreach (Rect r in blockers)
            {
                if (p.x > r.xMin - clear.x && p.x < r.xMax + clear.x && p.y > r.yMin - clear.y && p.y < r.yMax + clear.y) { blocked = true; break; }
            }
            if (blocked) continue;

            best = p;

            // Prefer a spot that doesn't sit on another gem; after 60 tries accept overlap rather than fail.
            if (attempt < 60 && OverlapsOtherGem(p, gemRect, half)) continue;
            return p;
        }

        return best;
    }

    private bool OverlapsOtherGem(Vector2 p, RectTransform self, Vector2 half)
    {
        foreach (Transform child in gemSpawnAreaRoot)
        {
            if (child == self || !child.gameObject.activeInHierarchy) continue;
            Vector2 o = ((RectTransform)child).anchoredPosition;
            if (Mathf.Abs(o.x - p.x) < half.x * 2f + 30f && Mathf.Abs(o.y - p.y) < half.y * 2f + 30f) return true;
        }
        return false;
    }

    // Adds the on-screen bounds (own rect + visible Graphics underneath) in the gem canvas space.
    private void AddBlocker(List<Rect> list, RectTransform blocker, RectTransform canvas)
    {
        if (blocker == null) return;

        Vector3[] c = new Vector3[4];
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;

        void Grow(RectTransform rt)
        {
            rt.GetWorldCorners(c);
            for (int i = 0; i < 4; i++)
            {
                Vector2 l = canvas.InverseTransformPoint(c[i]);
                if (l.x < minX) minX = l.x;
                if (l.x > maxX) maxX = l.x;
                if (l.y < minY) minY = l.y;
                if (l.y > maxY) maxY = l.y;
            }
        }

        Grow(blocker);
        foreach (Graphic g in blocker.GetComponentsInChildren<Graphic>(false))
        {
            if (g.color.a < 0.05f) continue;
            Grow(g.rectTransform);
        }

        list.Add(Rect.MinMaxRect(minX, minY, maxX, maxY));
    }

    private void TrapControllerFocus(List<Button> spawnedButtons)
    {
        if (spawnedButtons.Count <= 0) return;
        for (int i = 0; i < spawnedButtons.Count; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnLeft = spawnedButtons[(i == 0) ? spawnedButtons.Count - 1 : i - 1];
            nav.selectOnRight = spawnedButtons[(i == spawnedButtons.Count - 1) ? 0 : i + 1];
            spawnedButtons[i].navigation = nav;
        }
    }

    private void InitializeFocusState(GameObject target)
    {
        if (Gamepad.current != null && target != null && EventSystem.current != null)
        {
            StartCoroutine(SetFocusDelayed(target));
        }
    }

    private void TrapWarningFocus()
    {
        if (warningPanel == null) return;
        Button[] buttons = warningPanel.GetComponentsInChildren<Button>();
        if (buttons.Length < 2) return;

        // Assuming standard layout: 0 = Confirm, 1 = Cancel
        Button confirmBtn = buttons[0];
        Button cancelBtn = buttons[1];

        Navigation confirmNav = new Navigation { mode = Navigation.Mode.Explicit };
        confirmNav.selectOnLeft = cancelBtn;
        confirmNav.selectOnRight = cancelBtn;
        confirmNav.selectOnUp = null;
        confirmNav.selectOnDown = null;
        confirmBtn.navigation = confirmNav;

        Navigation cancelNav = new Navigation { mode = Navigation.Mode.Explicit };
        cancelNav.selectOnLeft = confirmBtn;
        cancelNav.selectOnRight = confirmBtn;
        cancelNav.selectOnUp = null;
        cancelNav.selectOnDown = null;
        cancelBtn.navigation = cancelNav;
    }

    private System.Collections.IEnumerator SetFocusDelayed(GameObject target)
    {
        yield return null;
        if (EventSystem.current != null && target != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target);
        }
    }

    private void Update()
    {
        if (!characterScreenRoot.activeSelf) return;

        if (!_isCurrentlyRewardPhase || _isClosing) return;

        if (GemPopupMenu.Instance != null && GemPopupMenu.Instance.gameObject.activeInHierarchy) return;

        // NEW: If we are in the middle of a Gauntlet Swap, let the InventoryManager handle the ESC/Cancel logic
        if (InventoryManager.Instance != null && InventoryManager.Instance.IsReplaceUIPending) return;

        HandleControllerSwitch();

        if (!_isWarningActive && EventSystem.current != null)
        {
            GameObject currentSel = EventSystem.current.currentSelectedGameObject;
            if (currentSel != null && currentSel != _lastSelectedReward && currentSel.transform.parent == gemSpawnAreaRoot)
            {
                _lastSelectedReward = currentSel;
                UpdateSmallDescription(_lastSelectedReward);
            }
        }

        bool cancelPressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                             (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);

        if (cancelPressed)
        {
            if (_isWarningActive) CancelClose();
            else ShowWarning();
        }
    }

    private void HandleControllerSwitch()
    {
        if (Gamepad.current == null || EventSystem.current == null) return;

        bool stickMoved = Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.2f || 
                         Gamepad.current.rightStick.ReadValue().sqrMagnitude > 0.2f;
        bool dpadPressed = Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.1f;
        
        bool buttonPressed = false;
        foreach (var control in Gamepad.current.allControls)
        {
            if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.wasPressedThisFrame)
            {
                buttonPressed = true;
                break;
            }
        }

        if (stickMoved || dpadPressed || buttonPressed)
        {
            GameObject current = EventSystem.current.currentSelectedGameObject;

            if (_isWarningActive)
            {
                // Force focus to warning buttons if it escaped
                Button[] buttons = warningPanel.GetComponentsInChildren<Button>();
                bool isFocusedOnWarning = false;
                foreach(var b in buttons) if (current == b.gameObject) isFocusedOnWarning = true;

                if (!isFocusedOnWarning)
                {
                    EventSystem.current.SetSelectedGameObject(warningCancelButton);
                    TrapWarningFocus();
                }
            }
            else if (current == null)
            {
                if (_lastSelectedReward != null) EventSystem.current.SetSelectedGameObject(_lastSelectedReward);
            }
        }
    }

    private void UpdateSmallDescription(GameObject highlightedGem)
    {
        DraggableGem gemData = highlightedGem.GetComponent<DraggableGem>();
        if (gemData != null)
        {
            rewardNameText.text = gemData.gemName.GetLocalizedString();
            rewardDescText.text = gemData.gemDescription.GetLocalizedString();
            if (rewardIcon != null)
            {
                rewardIcon.sprite = gemData.gemIcon;
                rewardIcon.color = Color.white;
            }
            if (descriptionPanelGroup != null) descriptionPanelGroup.alpha = 1f; // Fade in visibility
        }
    }

    public void ShowWarning()
    {
        // With the reward already taken there is nothing to lose by leaving, so don't ask.
        if (RewardClaimed && !_isOverflowMode)
        {
            ConfirmClose();
            return;
        }

        _isWarningActive = true;
        FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Error");
        ConfirmDialog.Dress(warningPanel);
        warningPanel.SetActive(true);
        warningPanel.transform.SetAsLastSibling();

        if (warningBodyText != null)
        {
            if (_isOverflowMode)
                warningBodyText.text = warningDiscardOverflowString.GetLocalizedString();
            else if (_currentlySlottedGem != null)
                warningBodyText.text = warningConfirmSelectionString.GetLocalizedString();
            else
                warningBodyText.text = warningLeaveNoRewardString.GetLocalizedString();
        }

        TrapWarningFocus();

        if (Gamepad.current != null && warningCancelButton != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(warningCancelButton);
        }
    }

    public void CancelClose()
    {
        _isWarningActive = false;
        warningPanel.SetActive(false);

        if (EventSystem.current != null)
        {
            StartCoroutine(RestoreRewardFocusDelayed());
        }
    }

    private System.Collections.IEnumerator RestoreRewardFocusDelayed()
    {
        yield return null;
        if (EventSystem.current == null) yield break;

        EventSystem.current.SetSelectedGameObject(null);
        
        if (_currentlySlottedGem != null && _currentlySlottedGem.gameObject.activeInHierarchy) 
        {
            EventSystem.current.SetSelectedGameObject(_currentlySlottedGem.gameObject);
        }
        else if (_lastSelectedReward != null && _lastSelectedReward.activeInHierarchy) 
        {
            EventSystem.current.SetSelectedGameObject(_lastSelectedReward);
        }
        else if (_activeRewardGems.Count > 0)
        {
            // Fallback to the first available reward gem
            foreach(var gem in _activeRewardGems)
            {
                if (gem != null && gem.gameObject.activeInHierarchy)
                {
                    EventSystem.current.SetSelectedGameObject(gem.gameObject);
                    break;
                }
            }
        }
    }

    public void ConfirmClose()
    {
        // The confirm button is shared with the inventory's own warning, which closes the screen itself.
        if (!_isCurrentlyRewardPhase) return;

        _isWarningActive = false;
        warningPanel.SetActive(false);
        PlayerStatsManager statsManager = FindFirstObjectByType<PlayerStatsManager>();
        if (statsManager != null && InventoryManager.Instance != null)
        {
            statsManager.SyncWithUI(InventoryManager.Instance.primaryGauntlet, InventoryManager.Instance.secondaryGauntlet);
        }
        CloseRewardMenu();
    }

    // The hand drags the board off screen, and the game only resumes once it has gone.
    private void CloseRewardMenu()
    {
        if (_isClosing) return;
        _isClosing = true;

        GauntletScreenFx.BlockInput(characterScreenRoot);

        GauntletHandRig hand = characterScreenRoot.GetComponentInChildren<GauntletHandRig>(false);
        if (hand != null && !GauntletScreenFx.ReduceMotion)
        {
            hand.PlayBoardSwipe((RectTransform)characterScreenRoot.transform, FinishCloseRewardMenu);
        }
        else
        {
            FinishCloseRewardMenu();
        }
    }

    private void FinishCloseRewardMenu()
    {
        _isClosing = false;
        _isCurrentlyRewardPhase = false;
        if (_infusionHint) { _infusionHint = false; KeyHints.Hide(); }
        GauntletScreenFx.CloseNow(characterScreenRoot);
        if (expBarRoot != null) expBarRoot.SetActive(true);
        if (descriptionPanelGroup != null) descriptionPanelGroup.alpha = 0f;

        if (gemSpawnAreaRoot != null && gemSpawnAreaRoot.TryGetComponent<Image>(out var bgImage))
        {
            bgImage.raycastTarget = false;

        }

        if (gemSpawnAreaRoot != null)
        {
            foreach (Transform child in gemSpawnAreaRoot)
            {
                child.DOKill(); // Stop animations before destroying
                Destroy(child.gameObject);
            }
        }

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        if (lookAction != null) lookAction.action.Enable();

        // Held until the closing click/button is released, so it cannot become an attack.
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RestoreWhenReleased(this);

        Time.timeScale = 1f;

        // A skill gem taken into a gauntlet on the first level: show which button casts it.
        DraggableGem taken = _currentlySlottedGem;
        if (taken != null && taken.LinkedGemData != null && taken.LinkedGemData.gemType == GemType.Skill
            && taken.GetComponentInParent<SkillSlotManager>(true) != null // the screen is already off by now
            && RunTracker.LevelDepth(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) == 1
            && TutorialNotificationManager.Instance != null && KeyHints.Enabled)
        {
            bool primary = InventoryManager.Instance == null || taken.transform.IsChildOf(InventoryManager.Instance.primaryGauntlet.transform);
            TutorialNotificationManager.Instance.ShowTutorial(primary, "Skill Gem");
        }
    }
}
