using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine.Localization;

public partial class InventoryManager : MonoBehaviour
{
    [Header("Localized Strings")]
    public LocalizedString gauntletPrimaryString;
    public LocalizedString gauntletSecondaryString;
    public LocalizedString warningUnequippedGemsString;
    public LocalizedString warningLeaveInventoryString;
    public LocalizedString warningDiscardGauntletString;
    
    [Header("Starting Equipment")]
    [SerializeField] private GameObject defaultGauntletPrefab;
    public GameObject DefaultGauntletPrefab => defaultGauntletPrefab;
    /// <summary>While set, a scene starts with bare hands instead of the default gauntlets (the tutorial hands them out).</summary>
    public static bool StartEmptyHanded;
    [HideInInspector] public GameObject activePrimaryPrefab;
    [HideInInspector] public GameObject activeSecondaryPrefab;

    private static InventoryManager _instance;
    public static InventoryManager Instance
    {
        get
        {
            if (_instance == null)
            {
                // This forces Unity to find the script even if the GameObject is disabled!
                _instance = FindFirstObjectByType<InventoryManager>(FindObjectsInactive.Include);
            }
            return _instance;
        }
    }

    [Header("Header Navigation")]
    [SerializeField] private Button headerTitleButton;
    [SerializeField] private Button returnButton;
    [SerializeField] private Button switchGauntletButton;

    [Header("Central Layout Configurations")]
public Transform primaryGauntlet;
    public Transform secondaryGauntlet;
    [SerializeField] private TMP_Text gauntletTitleText;

    [Header("Warning Dialog UI")]
    [SerializeField] private GameObject warningPanel;
    [SerializeField] private Button warningCancelBtn;
    [SerializeField] private Button warningConfirmBtn;
    [SerializeField] private TMP_Text warningBodyText;

    [Header("Details Panel Content bindings")]
    [SerializeField] private GameObject descriptionBoxAnchor;
    [SerializeField] private CanvasGroup detailCanvasGroup;
    [SerializeField] private TMP_Text detailNameText;
    public TMP_Text DetailNameText => detailNameText; // reused as the look/font template by the shrine screen
    public Image DetailPanelImage => descriptionBoxAnchor != null ? descriptionBoxAnchor.GetComponent<Image>() : null;
    [SerializeField] private TMP_Text detailTierText; // "Tier 2 - Polished", kept apart from the gem's own title
[SerializeField] private TMP_Text detailDescriptionText;
    [SerializeField] private Image detailIcon;

    [Header("Replace Gauntlet UI")]
    [SerializeField] private GameObject replaceGauntletPanel;
    [SerializeField] private Button replaceGauntletBtn;
    [SerializeField] private Button replaceDiscardBtn;

    [Header("Localization Keys")]
    [SerializeField] private LocalizedString primaryKey;
    [SerializeField] private LocalizedString secondaryKey;

    private bool _isInitialized = false;
    private GameObject _pendingGauntletPrefab;
    private GauntletRarity _pendingGauntletRarity;
    private bool _isReplaceUIPending = false;

    public bool IsReplaceUIPending => _isReplaceUIPending;

    /// <summary>True when the primary gauntlet is the page currently on screen.</summary>
    public bool IsDisplayingPrimary => _isDisplayingPrimary;

    /// <summary>The rail, the pouch, the swap bar and the gem card: found where they've been baked into the prefab, built
    /// where they haven't. Also what the bake runs, in the editor (CharacterScreenBaker).</summary>
    public void BuildScreen()
    {
        BuildGauntletSwitcher();
        BuildGemCard();
        BuildSwapBar();
    }

    private DraggableGem _lastSelectedGem;
    private bool _isWarningActive = false;
    private bool _isDisplayingPrimary = true;
    private DraggableGem _hoveredGem;
    private DraggableGem _focusedGem;
    private bool _gamepadHadControl;

    private void Awake()
    {
        BuildScreen();

        if (warningPanel != null) warningPanel.SetActive(false);
        HideSwapBarInstant();
        GauntletScreenFx.Ensure(gameObject);
        if (detailCanvasGroup != null) detailCanvasGroup.alpha = 0f;

        if (headerTitleButton != null)
        {
            headerTitleButton.onClick.AddListener(OnHeaderTitleClicked);
        }
    }

    private void OnHeaderTitleClicked()
    {
        if (Gamepad.current == null) return;
        FocusFirstGemOrSlot();
    }

    private void Start()
    {
        // --- THE FIX: Check the Backpack first! ---
        if (PersistentEquipment.Instance != null && PersistentEquipment.Instance.hasSavedData)
        {
            LoadEquipmentFromBackpack();
        }
        else
        {
            InitializeDefaultEquipment();
        }

        // NEW: Force a stats sync immediately so the player gets their bonuses without needing to open the menu
        PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
        if (stats != null)
        {
            stats.SyncWithUI(primaryGauntlet, secondaryGauntlet);
        }
        ForceLoadOnSpawn();
    }

    public void ForceLoadOnSpawn()
    {
        // Prevent double-loading if the player immediately opens the menu
        if (_isInitialized) return;
        _isInitialized = true;

        if (PersistentEquipment.Instance != null && PersistentEquipment.Instance.hasSavedData)
        {
            LoadEquipmentFromBackpack();
        }
        else
        {
            InitializeDefaultEquipment();
        }

        // Force a stats sync immediately so the player gets their bonuses
        PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
        if (stats != null)
        {
            stats.SyncWithUI(primaryGauntlet, secondaryGauntlet);
        }
    }

    /// <summary>
    /// Forces the displayed gear to be rebuilt from PersistentEquipment even if this
    /// InventoryManager already initialized itself. Used when loading a save file, where the
    /// backpack contents change underneath a UI that has survived from the previous scene.
    /// </summary>
    public void ReloadFromBackpack()
    {
        if (PersistentEquipment.Instance == null || !PersistentEquipment.Instance.hasSavedData)
        {
            Debug.LogWarning("[InventoryManager] ReloadFromBackpack called but the backpack is empty.");
            return;
        }

        _isInitialized = true;
        LoadEquipmentFromBackpack();

        PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
        if (stats != null) stats.SyncWithUI(primaryGauntlet, secondaryGauntlet);
    }

    private void LoadEquipmentFromBackpack()
    {
        PersistentEquipment pack = PersistentEquipment.Instance;
        RestorePouch(pack);

        // 1. Restore Primary Gauntlet
        if (pack.primaryGauntletPrefab != null && primaryGauntlet != null)
        {
            // Clear existing primary gauntlet clones
            ClearGauntletContainer(primaryGauntlet);

            activePrimaryPrefab = pack.primaryGauntletPrefab;
            GameObject newPrimary = Instantiate(pack.primaryGauntletPrefab, primaryGauntlet);
            newPrimary.transform.localPosition = Vector3.zero;
            newPrimary.transform.localScale = Vector3.one;

            GauntletManager pm = newPrimary.GetComponent<GauntletManager>();
            if (pm != null)
            {
                pm.InitializeGauntlet(true, pack.primaryRarity);
                RestoreGemsToGauntlet(pm, pack.primaryGems, pack.primaryGemTiers);

                if (pack.primarySkillGemPrefab != null && pm.SkillSlot != null)
                {
                    GameObject spawnedSkillGem = Instantiate(pack.primarySkillGemPrefab, pm.SkillSlot.transform);
                    DraggableGem skillGemScript = spawnedSkillGem.GetComponent<DraggableGem>();
                    SkillSlotManager skillSlotManager = pm.SkillSlot.GetComponent<SkillSlotManager>();

                    if (skillGemScript != null && skillSlotManager != null)
                    {
                        skillGemScript.parentAfterDrag = pm.SkillSlot.transform;
                        skillGemScript.Tier = pack.primarySkillGemTier;
                        if (skillGemScript.LinkedGemData is SkillGemData) skillSlotManager.SlotSkillGem(skillGemScript);
                        else EvictGemToBoard(skillGemScript); // saved when this kind was a skill gem
                    }
                }
            }
        }

        // 2. Restore Secondary Gauntlet
        if (pack.secondaryGauntletPrefab != null && secondaryGauntlet != null)
        {
            // Clear existing secondary gauntlet clones
            ClearGauntletContainer(secondaryGauntlet);

            activeSecondaryPrefab = pack.secondaryGauntletPrefab;
            GameObject newSecondary = Instantiate(pack.secondaryGauntletPrefab, secondaryGauntlet);
            newSecondary.transform.localPosition = Vector3.zero;
            newSecondary.transform.localScale = Vector3.one;

            GauntletManager sm = newSecondary.GetComponent<GauntletManager>();
            if (sm != null)
            {
                sm.InitializeGauntlet(false, pack.secondaryRarity);
                RestoreGemsToGauntlet(sm, pack.secondaryGems, pack.secondaryGemTiers); // Put gems back in slots!

                if (pack.secondarySkillGemPrefab != null && sm.SkillSlot != null)
                {
                    GameObject spawnedSkillGem = Instantiate(pack.secondarySkillGemPrefab, sm.SkillSlot.transform);
                    DraggableGem skillGemScript = spawnedSkillGem.GetComponent<DraggableGem>();
                    SkillSlotManager skillSlotManager = sm.SkillSlot.GetComponent<SkillSlotManager>();

                    if (skillGemScript != null && skillSlotManager != null)
                    {
                        skillGemScript.parentAfterDrag = sm.SkillSlot.transform;
                        skillGemScript.Tier = pack.secondarySkillGemTier;
                        if (skillGemScript.LinkedGemData is SkillGemData) skillSlotManager.SlotSkillGem(skillGemScript);
                        else EvictGemToBoard(skillGemScript); // saved when this kind was a skill gem
                    }
                }
            }
        }
    }

    /// <summary>
    /// Empties a gauntlet container, detaching each child before destroying it.
    ///
    /// Destroy is deferred to the end of the frame, so without the detach the old gauntlet is
    /// still a child while the replacement is being built. Anything that looks the container up
    /// this frame (PlayerStatsManager.SyncWithUI, for one) could then read the dying gauntlet
    /// instead of the new one.
    /// </summary>
    /// <summary>Bare hands: takes both gauntlets off (the tutorial starts like this; its chest hands one out).</summary>
    public void RemoveAllGauntlets()
    {
        ClearGauntletContainer(primaryGauntlet);
        ClearGauntletContainer(secondaryGauntlet);
        activePrimaryPrefab = activeSecondaryPrefab = null;

        PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
        if (stats != null) stats.SyncWithUI(primaryGauntlet, secondaryGauntlet);
    }

    private void ClearGauntletContainer(Transform container)
    {
        if (container == null) return;

        // ToList-style copy: reparenting while iterating the live child list would skip entries.
        List<Transform> children = new List<Transform>();
        foreach (Transform child in container) children.Add(child);

        foreach (Transform child in children)
        {
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
    }

    private void RestoreGemsToGauntlet(GauntletManager gm, List<GameObject> savedGems, List<int> savedTiers)
    {
        // The finger sockets in order, then one more entry for the wrist socket (PersistentEquipment.ExtractGems).
        int wrist = gm.fingerSlots.Count;
        for (int i = 0; i <= wrist && i < savedGems.Count; i++)
        {
            // Use currentActiveSlots instead of activeInHierarchy (which is false if UI is hidden)
            if (savedGems[i] == null || (i < wrist && i >= gm.currentActiveSlots)) continue;

            // An infusion saved in a finger, from before the wrist socket, moves to the wrist (or the board if that's taken).
            DraggableGem saved = savedGems[i].GetComponent<DraggableGem>();
            bool infusion = saved != null && saved.LinkedGemData is StatGemData data && data.IsInfusion;
            Transform slot = infusion ? (gm.InfusionSlot != null ? gm.InfusionSlot.transform : null)
                           : i < wrist ? gm.fingerSlots[i].transform : null;
            bool taken = slot != null && slot.GetComponentInChildren<DraggableGem>(true) != null;

            GameObject spawnedGem = Instantiate(savedGems[i], slot != null && !taken ? slot : gm.transform);
            spawnedGem.transform.localPosition = Vector3.zero;
            spawnedGem.transform.localScale = Vector3.one;

            DraggableGem gemScript = spawnedGem.GetComponent<DraggableGem>();
            if (gemScript == null) continue;
            if (savedTiers != null && i < savedTiers.Count) gemScript.Tier = Mathf.Clamp(savedTiers[i], 1, DraggableGem.MaxTier);
            if (slot == null || taken) { EvictGemToBoard(gemScript); continue; }

            // Ensure the gem knows it belongs in this slot so it doesn't fly away
            gemScript.parentAfterDrag = slot;
        }
    }

    public void InitializeDefaultEquipment()
    {
        // Don't do anything if we forgot to assign the prefab in the Inspector
        if (defaultGauntletPrefab == null || StartEmptyHanded) return;

        // 1. If Primary is empty, spawn a Basic Primary Gauntlet
        if (primaryGauntlet != null && primaryGauntlet.childCount == 0)
        {
            activePrimaryPrefab = defaultGauntletPrefab;

            GameObject newPrimary = Instantiate(defaultGauntletPrefab, primaryGauntlet);
            newPrimary.transform.localPosition = Vector3.zero;
            newPrimary.transform.localScale = Vector3.one;

            GauntletManager pm = newPrimary.GetComponent<GauntletManager>();
            if (pm != null) pm.InitializeGauntlet(true, GauntletRarity.Common); // true = Primary, Normal rarity
        }

        // 2. If Secondary is empty, spawn a Basic Secondary Gauntlet
        if (secondaryGauntlet != null && secondaryGauntlet.childCount == 0)
        {
            activeSecondaryPrefab = defaultGauntletPrefab;

            GameObject newSecondary = Instantiate(defaultGauntletPrefab, secondaryGauntlet);
            newSecondary.transform.localPosition = Vector3.zero;
            newSecondary.transform.localScale = Vector3.one;

            GauntletManager sm = newSecondary.GetComponent<GauntletManager>();
            if (sm != null) sm.InitializeGauntlet(false, GauntletRarity.Common); // false = Secondary, Normal rarity
        }
    }

    private void OnDisable()
    {
        KillOpenFx();
        _barTween?.Kill();
    }

    private void OnEnable()
    {
        ResetGauntletPositionsInstant();
        RefreshDescriptionPanel();
        PlayOpenFx();
        
        // If we are entering for a reward, let the RewardMenuManager handle focus!
        if (RewardMenuManager.Instance != null && RewardMenuManager.Instance.IsRewardModeActive()) return;

        // Use a coroutine to ensure the EventSystem is ready and visuals update correctly
        StopAllCoroutines(); 
        StartCoroutine(FocusTitleDelayed());
    }

    private System.Collections.IEnumerator FocusTitleDelayed()
    {
        // Wait for the end of frame or at least one frame to let UI settle
        yield return null;
        SetupNavigation();
        FocusTitle();
    }

    private void Update()
    {
        RefreshRailPipsThrottled(); // the cards' socket dots follow gems as they move

        if (GauntletScreenFx.IsClosing(gameObject)) return; // fading out: no more input

        if (GemPopupMenu.Instance != null && GemPopupMenu.Instance.gameObject.activeInHierarchy) return;

        // Runs before the reward-mode return below, because gems are hovered in reward mode too.
        HandleInputModeChange();

        // NEW: Prioritize Replace UI inputs even in Reward Mode to prevent overlapping cancel handling
        if (_isReplaceUIPending)
        {
            HandleCancelInput();
            HandleControllerSwitch();
            return;
        }

        if (RewardMenuManager.Instance != null && RewardMenuManager.Instance.IsRewardModeActive()) return;

        HandleCancelInput();
        HandleControllerSwitch();
    }

    /// <summary>
    /// Hands the highlight over when the player swaps between mouse and controller.
    ///
    /// Each device leaves its own highlight behind: a controller-selected gem stays selected
    /// until something else is selected, and a hovered gem stays hovered until the pointer moves
    /// off it. Whichever device is no longer driving therefore leaves a stale bracket sitting
    /// next to the live one. Clearing the outgoing device's highlight on the switch is what keeps
    /// exactly one indicator on screen.
    ///
    /// Deliberately fires only on the transition. Doing this every frame would erase the
    /// controller's own bracket the moment it drew one.
    /// </summary>
    private void HandleInputModeChange()
    {
        bool gamepadNow = InputHelper.IsGamepadLastUsed();
        if (gamepadNow == _gamepadHadControl) return;

        _gamepadHadControl = gamepadNow;

        // The popups drive focus deliberately, so leave their buttons alone.
        if (_isWarningActive || _isReplaceUIPending) return;

        // Placement mode owns the selection: it IS the player's cursor for the gem being carried.
        // Note the popup's GameObject can be inactive while placing, so the guard at the top of
        // Update does not cover this.
        if (GemPopupMenu.Instance != null && GemPopupMenu.Instance.IsPlacingMode) return;

        if (gamepadNow) ClearHoverHighlight();
        else ClearSelectionHighlight();
    }

    /// <summary>Mouse took over: drop the EventSystem selection so OnDeselect clears its bracket.</summary>
    private void ClearSelectionHighlight()
    {
        if (EventSystem.current == null) return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current == null) return;

        // Only give up focus that belongs to the gem board, never the header buttons.
        if (IsFocusedOnGemOrSlot(current)) EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>Controller took over: the pointer is not moving any more, so clear its highlight.</summary>
    private void ClearHoverHighlight()
    {
        if (_hoveredGem != null)
        {
            _hoveredGem.HideSelectionBracket();
            SetHoveredGem(_hoveredGem, false);
        }

        GauntletManager activeManager = GetActiveGauntletManager();
        if (activeManager != null) activeManager.HideBracket();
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
                // Force focus to warning buttons if it escaped to background or header
                if (current == null || (current != warningConfirmBtn.gameObject && current != warningCancelBtn.gameObject))
                {
                    EventSystem.current.SetSelectedGameObject(warningCancelBtn.gameObject);
                    TrapWarningFocus();
                }
            }
            else if (current == null)
            {
                if (_isReplaceUIPending)
                {
                    EventSystem.current.SetSelectedGameObject(replaceGauntletBtn.gameObject);
                }
                else
                {
                    SetupNavigation();
                    FocusTitle();
                }
            }
        }
    }

    private void TrapWarningFocus()
    {
        if (warningConfirmBtn == null || warningCancelBtn == null) return;

        Navigation confirmNav = new Navigation { mode = Navigation.Mode.Explicit };
        confirmNav.selectOnLeft = warningCancelBtn;
        confirmNav.selectOnRight = warningCancelBtn;
        confirmNav.selectOnUp = null;
        confirmNav.selectOnDown = null;
        warningConfirmBtn.navigation = confirmNav;

        Navigation cancelNav = new Navigation { mode = Navigation.Mode.Explicit };
        cancelNav.selectOnLeft = warningConfirmBtn;
        cancelNav.selectOnRight = warningConfirmBtn;
        cancelNav.selectOnUp = null;
        cancelNav.selectOnDown = null;
        warningCancelBtn.navigation = cancelNav;
    }

private void HandleCancelInput()
    {
        bool cancelPressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                             (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);

        if (cancelPressed)
        {
            if (_isWarningActive)
            {
                if (_isReplaceUIPending) CancelDiscardWarning();
                else CancelClose();
            }
            else
            {
                // 1. Figure out exactly what the player is currently focused on
                GameObject currentSel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

                // 2. HIGHEST PRIORITY: If we are in the gem grid, escape to the title loop first!
                if (IsFocusedOnGemOrSlot(currentSel))
                {
                    FocusTitle();
                }
                // 3. We are already safely in the title navigation loop
                else
                {
                    // Now we check what kind of warning to show!
                    if (_isReplaceUIPending)
                    {
                        ShowDiscardGauntletWarning();
                    }
                    else
                    {
                        TryCloseCharacterScreen();
                    }
                }
            }
        }
    }

private bool IsFocusedOnGemOrSlot(GameObject obj)
    {
        if (obj == null) return false;

        // Check if the highlighted object is a gem (covers loose gems on the board)
        if (obj.GetComponent<DraggableGem>() != null) return true;

        // Check if it belongs to one of the gauntlet containers (covers empty slots)
        return obj.transform.IsChildOf(primaryGauntlet) || obj.transform.IsChildOf(secondaryGauntlet);
    }

    // --- REFINED GAUNTLET ANIMATIONS ---
    private void ResetGauntletPositionsInstant()
    {
        // Clear any stale swap state first, so the page below is drawn for a normal view.
        HideSwapBarInstant();
        _isReplaceUIPending = false;
        _pendingGauntletPrefab = null;

        _isDisplayingPrimary = true;
        ShowGauntletPage();
        PlaceDescriptionCard();
    }

    /// <summary>Flips to the other gauntlet. There is no slide any more: the page changes on the spot.</summary>
    public void ToggleEquippedGauntletDisplay() => ShowGauntlet(!_isDisplayingPrimary);

    /// <summary>Shows the primary or the secondary gauntlet. Does nothing if that one is already on screen.</summary>
    public void ShowGauntlet(bool primary)
    {
        if (primary == _isDisplayingPrimary) return;

        _isDisplayingPrimary = primary;
        _animateSwitch = true;
        ShowGauntletPage();
        _animateSwitch = false;
        PlaySwitchFx();

        SetupNavigation();
        FocusTitle();
    }

    // Puts the gauntlet page, title, replace button and switcher in line with _isDisplayingPrimary.
    private void ShowGauntletPage()
    {
        primaryGauntlet.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;
        secondaryGauntlet.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;
        primaryGauntlet.gameObject.SetActive(_isDisplayingPrimary);
        secondaryGauntlet.gameObject.SetActive(!_isDisplayingPrimary);

        if (gauntletTitleText != null)
            gauntletTitleText.text = _isDisplayingPrimary ? gauntletPrimaryString.GetLocalizedString() : gauntletSecondaryString.GetLocalizedString();

        UpdateReplaceButtonText();
        RefreshGauntletSwitcher();
    }


    public void AnimateGemArrivalDrops(List<GameObject> spawnedGems)
    {
        foreach (GameObject gem in spawnedGems)
        {
            if (gem == null) continue;

            RectTransform rect = gem.GetComponent<RectTransform>();
            if (rect == null) continue;

            Vector2 targetPos = rect.anchoredPosition;

            rect.anchoredPosition = new Vector2(targetPos.x, targetPos.y + 600f);
            rect.localScale = Vector3.zero;

            Sequence dropSeq = DOTween.Sequence();
            dropSeq.Join(rect.DOAnchorPos(targetPos, 0.45f).SetEase(Ease.OutBounce));
            dropSeq.Join(rect.DOScale(Vector3.one, 0.35f).SetEase(Ease.OutBack));
            dropSeq.SetUpdate(true);
            dropSeq.SetLink(gem); // Link to the gem's lifecycle to avoid Safe Mode warnings
        }
    }

    public void AnimateSingleGemDrop(DraggableGem gem)
    {
        if (gem == null) return;
        gem.transform.DOKill();
        AnimateGemArrivalDrops(new List<GameObject> { gem.gameObject });
    }

    // --- CLOSING & WARNINGS ---
    /// <summary>The inventory key pressed again. Only closes the plain inventory, not a screen waiting on a decision.</summary>
    public void CloseFromInventoryKey()
    {
        if (GauntletScreenFx.IsClosing(gameObject) || _isWarningActive || _isReplaceUIPending) return;
        if (GemPopupMenu.Instance != null && GemPopupMenu.Instance.gameObject.activeInHierarchy) return;
        if (RewardMenuManager.Instance != null && RewardMenuManager.Instance.IsRewardModeActive()) return;
        if (Mouse.current != null && Mouse.current.leftButton.isPressed) return; // mid-drag: the gem is still in hand

        TryCloseCharacterScreen();
    }

    public void TryCloseCharacterScreen()
    {
        // NEW: If a swap is pending, you can't just 'exit'. You must deal with the gauntlet.
        // Redirecting to the Discard Warning ensures the player knows they are giving up the item.
        if (_isReplaceUIPending)
        {
            ShowDiscardGauntletWarning();
            return;
        }

        // The reward menu decides for itself whether to ask, and owns the shared warning's buttons while it's open.
        if (RewardMenuManager.Instance != null && RewardMenuManager.Instance.IsRewardModeActive())
        {
            warningConfirmBtn.onClick.RemoveAllListeners();
            warningCancelBtn.onClick.RemoveAllListeners();
            RewardMenuManager.Instance.ShowWarning();
            return;
        }

        bool hasUnequippedGems = false;
        foreach (DraggableGem gem in GetComponentsInChildren<DraggableGem>(false))
        {
            bool isRewardGem = (RewardMenuManager.Instance != null && !RewardMenuManager.Instance.CanDragGem(gem));
            if (!gem.IsEquipped() && !isRewardGem)
            {
                hasUnequippedGems = true;
                break;
            }
        }

        // Plain closing needs no confirmation. Gems left on the board still ask, because only socketed gems are
        // carried to the next level.
        if (!hasUnequippedGems)
        {
            ConfirmClose();
            return;
        }

        _isWarningActive = true;
        ConfirmDialog.Dress(warningPanel);
        warningPanel.SetActive(true);
        warningPanel.transform.SetAsLastSibling();

        if (warningBodyText != null)
        {
            warningBodyText.text = hasUnequippedGems
                ? warningUnequippedGemsString.GetLocalizedString()
                : warningLeaveInventoryString.GetLocalizedString();
        }

        warningConfirmBtn.onClick.RemoveAllListeners();
        warningConfirmBtn.onClick.AddListener(ConfirmClose);
        warningCancelBtn.onClick.RemoveAllListeners();
        warningCancelBtn.onClick.AddListener(CancelClose);

        TrapWarningFocus();

        if (InputHelper.IsGamepadLastUsed() && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(warningCancelBtn.gameObject);
        }
    }

    public void CancelClose()
    {
        _isWarningActive = false;
        warningPanel.SetActive(false);

        if (InputHelper.IsGamepadLastUsed() && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            if (_lastSelectedGem != null) EventSystem.current.SetSelectedGameObject(_lastSelectedGem.gameObject);
            else FocusTitle();
        }
    }

    public void ConfirmClose()
    {
        _isWarningActive = false;
        warningPanel.SetActive(false);

        PlayerStatsManager statsManager = FindFirstObjectByType<PlayerStatsManager>();
        if (statsManager != null) statsManager.SyncWithUI(primaryGauntlet, secondaryGauntlet);

        // Release OUR hold in both branches. TryEquipNewGauntlet suspends input under this object,
        // but GauntletMenu lives on the always-active UIManager, so the branch below effectively
        // always takes ResumeGame - which only releases GauntletMenu's own hold. Leaving this one
        // behind kept input suspended forever after swapping a gauntlet.
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RestoreWhenReleased(this);

        GauntletMenu gauntletMenu = FindFirstObjectByType<GauntletMenu>();
        if (gauntletMenu != null && gauntletMenu.gameObject.activeInHierarchy)
        {
            // Pause menu only exists underneath if the player opened it with Esc first.
            if (gauntletMenu.IsPaused) gauntletMenu.ResumeGame();
            else gauntletMenu.CloseInventoryOnly();
        }
        else
        {
            if (gauntletMenu != null) gauntletMenu.CloseUpgradeMenu();
            gameObject.SetActive(false);

            Time.timeScale = 1f;
        }
    }

    // --- UX HELPERS ---
    public void FocusTitle()
    {
        if (Gamepad.current == null || EventSystem.current == null) return;
        if (!InputHelper.IsGamepadLastUsed()) return;

        if (headerTitleButton != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(headerTitleButton.gameObject);
        }
    }

    public void FocusFirstAvailableGem()
    {
        if (Gamepad.current == null || EventSystem.current == null) return;
        if (!InputHelper.IsGamepadLastUsed()) return;

        DraggableGem[] allGems = GetComponentsInChildren<DraggableGem>();
        GameObject target = null;

        foreach (var gem in allGems)
        {
            if (gem != null && gem.gameObject.activeInHierarchy)
            {
                target = gem.gameObject;
                break;
            }
        }

        if (target != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target);
        }
        else
        {
            // If no gems are found, focus a slot or the title so focus isn't lost!
            FocusFirstGemOrSlot();
        }
    }

    public void FocusFirstGemOrSlot()
    {
        if (!InputHelper.IsGamepadLastUsed()) return;

        GauntletManager activeManager = GetActiveGauntletManager();
        if (activeManager == null) return;
        
        Selectable first = null;

        // Strictly check slots in index order (Index 0 = Slot 1)
        for (int i = 0; i < activeManager.fingerSlots.Count; i++)
        {
            GameObject slotObj = activeManager.fingerSlots[i];
            if (slotObj == null || !slotObj.activeInHierarchy) continue;

            Selectable sel = GetSelectableFromSlot(slotObj);
            // Check interactability on the actual target (Gem or Slot)
            if (sel != null && sel.interactable)
            {
                first = sel;
                break;
            }
        }
        
        // If no finger slots found, try skill slot
        if (first == null && activeManager.SkillSlot != null && activeManager.SkillSlot.activeInHierarchy)
        {
            Selectable sel = GetSelectableFromSlot(activeManager.SkillSlot);
            if (sel != null && sel.interactable) first = sel;
        }
        
        if (first != null && EventSystem.current != null)
        {
            Debug.Log($"[InventoryManager] South Button Confirm -> Focusing: {first.gameObject.name} (Parent: {first.transform.parent.name})");
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }

    private GauntletManager GetActiveGauntletManager()
    {
        Transform target = _isDisplayingPrimary ? primaryGauntlet : secondaryGauntlet;
        if (target == null) return null;
        return target.GetComponentInChildren<GauntletManager>(true); // Include inactive to be safe
    }

    private Selectable GetSelectableFromSlot(GameObject slotObj)
    {
        if (slotObj == null) return null;
        
        // Check for gem first
        DraggableGem gem = slotObj.GetComponentInChildren<DraggableGem>(true);
        if (gem != null)
        {
            Selectable gemSel = gem.GetComponent<Selectable>();
            if (gemSel != null) 
            {
                return gemSel;
            }
        }
        
        // Fallback to slot itself
        return slotObj.GetComponent<Selectable>();
    }

    public void SetupNavigation()
    {
        GauntletManager activeManager = GetActiveGauntletManager();
        if (activeManager == null || headerTitleButton == null) return;

        // 1. HARD RESET: Clear navigation for EVERYTHING in the gauntlet hierarchy
        Selectable[] allHierarchySelectables = activeManager.GetComponentsInChildren<Selectable>(true);
        foreach(var s in allHierarchySelectables)
        {
            Navigation n = s.navigation;
            n.mode = Navigation.Mode.None;
            s.navigation = n;
        }

        List<Selectable> selectables = new List<Selectable>();
        List<Selectable> allPotentialSlots = new List<Selectable>();
        
        // 2. Collect the 'best' selectable for each finger slot in strict order
        if (activeManager.fingerSlots != null)
        {
            foreach (GameObject slotObj in activeManager.fingerSlots)
            {
                if (slotObj == null) continue;
                Selectable sel = GetSelectableFromSlot(slotObj);
                if (sel != null) allPotentialSlots.Add(sel);
            }
        }
        
        if (activeManager.SkillSlot != null)
        {
            Selectable sel = GetSelectableFromSlot(activeManager.SkillSlot);
            if (sel != null) allPotentialSlots.Add(sel);
        }

        if (activeManager.InfusionSlot != null)
        {
            Selectable sel = GetSelectableFromSlot(activeManager.InfusionSlot);
            if (sel != null) allPotentialSlots.Add(sel);
        }

        foreach (GemPouchSlot slot in _pouchSlots)
        {
            Selectable held = slot.Gem != null ? slot.Gem.GetComponent<Selectable>() : null;
            if (held != null) allPotentialSlots.Add(held);
        }

        // 3. Filter for interactable selectables
        foreach (Selectable sel in allPotentialSlots)
        {
            if (sel.gameObject.activeInHierarchy && sel.interactable)
            {
                selectables.Add(sel);
            }
        }
        
        // Add reward gems to the loop if they exist
        Transform rewardContainer = GameObject.Find("Reward_Gem_Container")?.transform;
        if (rewardContainer != null)
        {
            foreach (Transform child in rewardContainer)
            {
                if (child.gameObject.activeInHierarchy)
                {
                    Selectable sel = child.GetComponent<Selectable>();
                    if (sel != null && sel.interactable) selectables.Add(sel);
                }
            }
        }

        if (selectables.Count == 0)
        {
            Debug.LogWarning("[InventoryManager] No interactable selectables found for navigation!");
            return;
        }
        
        // 3. HEADER NAVIGATION: Return <-> Title <-> SwitchGauntlet (Closed Horizontal Loop)
        // Vertical navigation into the gem grid is DISABLED per user request.
        Navigation titleNav = headerTitleButton.navigation;
        titleNav.mode = Navigation.Mode.Explicit;
        titleNav.selectOnUp = null;
        titleNav.selectOnDown = null; 

        if (returnButton != null)
        {
            Navigation returnNav = returnButton.navigation;
            returnNav.mode = Navigation.Mode.Explicit;
            returnNav.selectOnUp = null;
            returnNav.selectOnDown = null;

            titleNav.selectOnLeft = returnButton;
            returnNav.selectOnRight = headerTitleButton;

            if (switchGauntletButton != null)
            {
                returnNav.selectOnLeft = switchGauntletButton;
            }
            else
            {
                returnNav.selectOnLeft = headerTitleButton;
            }
            returnButton.navigation = returnNav;
        }

        if (switchGauntletButton != null)
        {
            Navigation switchNav = switchGauntletButton.navigation;
            switchNav.mode = Navigation.Mode.Explicit;
            switchNav.selectOnUp = null;
            // Only allow down if the Replace UI is active (popup interaction)
            switchNav.selectOnDown = _isReplaceUIPending ? replaceGauntletBtn : null;

            titleNav.selectOnRight = switchGauntletButton;
            switchNav.selectOnLeft = headerTitleButton;

            if (returnButton != null)
            {
                switchNav.selectOnRight = returnButton;
            }
            else
            {
                switchNav.selectOnRight = headerTitleButton;
            }
            switchGauntletButton.navigation = switchNav;
        }

        headerTitleButton.navigation = titleNav;
        
        // 5. SLOT LOOP: Circular linear navigation
        int count = selectables.Count;
        for (int i = 0; i < count; i++)
        {
            Navigation nav = selectables[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            
            nav.selectOnLeft = selectables[(i == 0) ? count - 1 : i - 1];
            nav.selectOnRight = selectables[(i == count - 1) ? 0 : i + 1];
            nav.selectOnUp = selectables[(i == 0) ? count - 1 : i - 1];
            nav.selectOnDown = selectables[(i == count - 1) ? 0 : i + 1];

            selectables[i].navigation = nav;
        }
    }

    public bool TryEquipNewGauntlet(GameObject gauntletPrefab, GauntletRarity rarity)
    {
        if (gauntletPrefab == null) return false;

        // --- THE FIX: Force the inventory open so the player sees what is happening! ---
        if (!gameObject.activeInHierarchy || GauntletScreenFx.IsClosing(gameObject))
        {
            GauntletScreenFx.Open(gameObject);
            Time.timeScale = 0f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // This path opens the screen without going through GauntletMenu.PauseGame, so it has
            // to suspend gameplay input itself or clicks in here reach PlayerCombat.
            if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.Suspend(this);
            // Note: If you have a player input script to disable (like camera look), disable it here!
        }

        // Check Primary First
        // (an empty hand, unless the other wears what can't be worn with it: then that's the one that goes)
        if (primaryGauntlet.childCount == 0)
        {
            ForceReplaceGauntlet(!Clash(gauntletPrefab, activeSecondaryPrefab), gauntletPrefab, rarity);
            return true;
        }
        // Check Secondary Next
        else if (secondaryGauntlet.childCount == 0)
        {
            ForceReplaceGauntlet(Clash(gauntletPrefab, activePrimaryPrefab), gauntletPrefab, rarity);
            return true;
        }

        // Both are full! Trigger the Replace UI
        ShowReplaceGauntletPanel(gauntletPrefab, rarity);
        return false;
    }

    // --- NEW: Gauntlet Swap UI Methods ---
    private void ShowReplaceGauntletPanel(GameObject prefab, GauntletRarity rarity)
    {
        _pendingGauntletPrefab = prefab;
        _pendingGauntletRarity = rarity;
        _isReplaceUIPending = true;
        if (!CanReplace(_isDisplayingPrimary) && CanReplace(!_isDisplayingPrimary)) ShowGauntlet(!_isDisplayingPrimary); // to the hand it can take

        if (replaceGauntletPanel != null)
        {
            replaceGauntletPanel.SetActive(true);
            ShowSwapBar();
        }

        RefreshGauntletSwitcher(); // the rail cards switch to "Will be replaced" / "Keep"
        RefreshDescriptionPanel(); // moves the gem card out from under the bar

        // --- THE FIX: Trap Controller Navigation to the Popup! ---
        if (replaceGauntletBtn != null && replaceDiscardBtn != null)
        {
            // NEW: Link header to the popup
            if (switchGauntletButton != null)
            {
                Navigation headerNav = switchGauntletButton.navigation;
                headerNav.selectOnDown = replaceGauntletBtn;
                switchGauntletButton.navigation = headerNav;
            }

            Navigation replaceNav = new Navigation { mode = Navigation.Mode.Explicit };
            replaceNav.selectOnDown = replaceDiscardBtn;
            replaceNav.selectOnUp = switchGauntletButton; // Link back to header
            replaceNav.selectOnLeft = null;
            replaceNav.selectOnRight = null;
            replaceGauntletBtn.navigation = replaceNav;

            Navigation discardNav = new Navigation { mode = Navigation.Mode.Explicit };
            discardNav.selectOnDown = null;
            discardNav.selectOnUp = replaceGauntletBtn;
            discardNav.selectOnLeft = null;
            discardNav.selectOnRight = null;
            replaceDiscardBtn.navigation = discardNav;
        }

        if (replaceGauntletBtn != null)
        {
            replaceGauntletBtn.onClick.RemoveAllListeners();
            replaceGauntletBtn.onClick.AddListener(() => ConfirmReplace(_isDisplayingPrimary));
            UpdateReplaceButtonText();
        }

        if (replaceDiscardBtn != null)
        {
            replaceDiscardBtn.onClick.RemoveAllListeners();
            replaceDiscardBtn.onClick.AddListener(ShowDiscardGauntletWarning);
        }

        // Lock controller focus to the popup!
        if (InputHelper.IsGamepadLastUsed() && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(replaceGauntletBtn.gameObject);
        }
    }

    private void ShowDiscardGauntletWarning()
    {
        _isWarningActive = true;
        ConfirmDialog.Dress(warningPanel);
        warningPanel.SetActive(true);
        warningPanel.transform.SetAsLastSibling();

        if (warningBodyText != null)
        {
            warningBodyText.text = (warningDiscardGauntletString != null) 
                ? warningDiscardGauntletString.GetLocalizedString() 
                : "Are you sure you want to discard this gauntlet? It will be lost forever.";
        }

        warningConfirmBtn.onClick.RemoveAllListeners();
        warningConfirmBtn.onClick.AddListener(ConfirmDiscardPending);
        
        warningCancelBtn.onClick.RemoveAllListeners();
        warningCancelBtn.onClick.AddListener(CancelDiscardWarning);

        TrapWarningFocus();

        if (InputHelper.IsGamepadLastUsed() && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(warningCancelBtn.gameObject);
        }
    }

    private void ConfirmDiscardPending()
    {
        _isWarningActive = false;
        warningPanel.SetActive(false);
        DiscardPendingGauntlet();
    }

    private void CancelDiscardWarning()
    {
        _isWarningActive = false;
        warningPanel.SetActive(false);
        if (InputHelper.IsGamepadLastUsed() && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(replaceGauntletBtn.gameObject);
        }
    }

    private void UpdateReplaceButtonText()
    {
        if (replaceGauntletBtn == null) return;

        // "Replace Primary" / "Replace Secondary": the button names the gauntlet it is about to overwrite.
        // (It used to say just "Primary", which nobody could read as an action.)
        var localizeEvent = replaceGauntletBtn.GetComponentInChildren<UnityEngine.Localization.Components.LocalizeStringEvent>(true);
        if (localizeEvent != null) localizeEvent.enabled = false;

        TMP_Text label = replaceGauntletBtn.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            string hand = SwitcherWord(_isDisplayingPrimary ? primaryKey : secondaryKey, _isDisplayingPrimary ? "Primary" : "Secondary");
            label.text = string.Format(Loc("Gauntlet Replace Format", "Replace {0}"), hand);
            if (_isReplaceUIPending)
            {
                bool can = CanReplace(_isDisplayingPrimary);
                replaceGauntletBtn.interactable = can;
                if (!can) label.text = MetaUi.L("Meta_NoPair", GauntletLabel(DataOf(_isDisplayingPrimary ? activeSecondaryPrefab : activePrimaryPrefab)));
            }
        }
    }

    private void ConfirmReplace(bool isPrimary)
    {
        if (!_isReplaceUIPending || _pendingGauntletPrefab == null) return; // already confirmed; the bar is still sliding away
        if (!CanReplace(isPrimary)) return;
        HideSwapBar();
        _isReplaceUIPending = false;
        PlaceDescriptionCard();

        ForceReplaceGauntlet(isPrimary, _pendingGauntletPrefab, _pendingGauntletRarity);
        _pendingGauntletPrefab = null;

        SetupNavigation(); // Restore header navigation
        PlayReplacedFx();
    }

    private void DiscardPendingGauntlet()
    {
        _isWarningActive = false;
        if (warningPanel != null) warningPanel.SetActive(false);
        
        HideSwapBar();
        _isReplaceUIPending = false;
        PlaceDescriptionCard();
        _pendingGauntletPrefab = null;
        RefreshGauntletSwitcher();

        SetupNavigation(); // Restore header navigation
        FocusFirstAvailableGem();
    }

    // 2. FORCE REPLACE: Overwrites a specific hand and safely evicts its gems.
    public void ForceReplaceGauntlet(bool isPrimary, GameObject gauntletPrefab, GauntletRarity rarity)
    {
        if (isPrimary) activePrimaryPrefab = gauntletPrefab;
        else activeSecondaryPrefab = gauntletPrefab;

        Transform targetSlot = isPrimary ? primaryGauntlet : secondaryGauntlet;
        if (rarity == GauntletRarity.UltraRare) SteamAchievements.Unlock(SteamAchievements.UltraRareGauntlet);

        DraggableGem savedSkillGem = null;
        List<DraggableGem> savedStatGems = new List<DraggableGem>();

        // Step 1: Lift the old gems out so they survive the swap.
        //
        // These used to be dumped straight onto the reward board, which quietly destroyed them:
        // Reward_Gem_Container is the same object RewardMenuManager uses as its gem spawn area, and
        // that wipes all of its children whenever the reward menu opens or closes. The skill gem
        // survived only because it was re-slotted instead. Stat gems are now carried across too,
        // and only genuine overflow reaches the board.
        GauntletManager oldManager = targetSlot.GetComponentInChildren<GauntletManager>(true);
        if (oldManager != null)
        {
            //saves skill gem as well now
            if (oldManager.SkillSlot != null)
            {
                savedSkillGem = oldManager.SkillSlot.GetComponentInChildren<DraggableGem>(true);
                if (savedSkillGem != null)
                {
                    savedSkillGem.transform.SetParent(transform); // Temporarily hide it in the inventory root
                }
            }

            foreach (GameObject slot in new List<GameObject>(oldManager.fingerSlots) { oldManager.InfusionSlot })
            {
                if (slot == null) continue;

                DraggableGem gem = slot.GetComponentInChildren<DraggableGem>(true);
                if (gem != null)
                {
                    savedStatGems.Add(gem);
                    gem.transform.SetParent(transform); // Park it in the inventory root for now
                }
            }
        }

        // Step 2: Destroy the old gauntlet. The rescued gems are parented elsewhere by now, so
        // there is nothing left here to preserve.
        foreach (Transform child in targetSlot)
        {
            Destroy(child.gameObject);
        }

        // Step 3: Spawn the new gauntlet
        GameObject newGauntlet = Instantiate(gauntletPrefab, targetSlot);
        newGauntlet.transform.localPosition = Vector3.zero;
        newGauntlet.transform.localScale = Vector3.one;

        GauntletManager gm = newGauntlet.GetComponent<GauntletManager>();
        if (gm != null)
        {
            gm.InitializeGauntlet(isPrimary, rarity);

            if (savedSkillGem != null && gm.SkillSlot != null)
            {
                SkillSlotManager skillSlotManager = gm.SkillSlot.GetComponent<SkillSlotManager>();
                if (skillSlotManager != null)
                {
                    savedSkillGem.parentAfterDrag = gm.SkillSlot.transform;
                    skillSlotManager.SlotSkillGem(savedSkillGem);
                }
            }

            RestoreStatGemsAfterSwap(gm, savedStatGems);
        }
        else
        {
            // No manager on the new gauntlet, so there is nowhere to put them back.
            foreach (DraggableGem gem in savedStatGems) EvictGemToBoard(gem);
        }

        // Step 4: Reset UI layout so the player sees their new gear
        if (isPrimary && !_isDisplayingPrimary) ToggleEquippedGauntletDisplay();
        else if (!isPrimary && _isDisplayingPrimary) ToggleEquippedGauntletDisplay();

        RefreshGauntletSwitcher();
        FocusFirstAvailableGem();
    }

    /// <summary>
    /// Puts the rescued stat gems back into the new gauntlet, in their old order, filling only the
    /// slots it has actually unlocked. Anything that no longer fits goes to the board.
    /// </summary>
    private void RestoreStatGemsAfterSwap(GauntletManager gm, List<DraggableGem> savedGems)
    {
        int nextSlot = 0;

        foreach (DraggableGem gem in savedGems)
        {
            if (gem == null) continue;

            // The infusion goes back on the wrist.
            if (gem.LinkedGemData is StatGemData data && data.IsInfusion)
            {
                Transform wrist = gm.InfusionSlot != null ? gm.InfusionSlot.transform : null;
                if (wrist == null || wrist.GetComponentInChildren<DraggableGem>(true) != null) EvictGemToBoard(gem);
                else SocketGem(gem, wrist);
                continue;
            }

            // Find the next free unlocked slot.
            while (nextSlot < gm.fingerSlots.Count && nextSlot < gm.currentActiveSlots &&
                   gm.fingerSlots[nextSlot] != null &&
                   gm.fingerSlots[nextSlot].GetComponentInChildren<DraggableGem>(true) != null)
            {
                nextSlot++;
            }

            bool hasRoom = nextSlot < gm.fingerSlots.Count && nextSlot < gm.currentActiveSlots &&
                           gm.fingerSlots[nextSlot] != null;

            if (!hasRoom || !gm.Accepts(gem, gm.fingerSlots[nextSlot].transform))
            {
                // The new gauntlet has fewer sockets than the old one (or it's an infusion, and this is no gauntlet for
                // one), so this gem cannot come with.
                EvictGemToBoard(gem);
                continue;
            }

            SocketGem(gem, gm.fingerSlots[nextSlot].transform);
            nextSlot++;
        }
    }

    private static void SocketGem(DraggableGem gem, Transform slot)
    {
        gem.parentAfterDrag = slot;
        gem.transform.SetParent(slot);
        gem.transform.localPosition = Vector3.zero;
        gem.transform.localScale = Vector3.one;

        RectTransform gemRect = gem.GetComponent<RectTransform>();
        RectTransform slotRect = slot.GetComponent<RectTransform>();
        if (gemRect != null && slotRect != null) gemRect.sizeDelta = slotRect.rect.size;
    }

    /// <summary>
    /// Drops a gem onto the reward board. Note this is a lossy destination: the reward menu clears
    /// that container when it opens or closes, so only use it when there is genuinely no socket.
    /// </summary>
    private void EvictGemToBoard(DraggableGem gem)
    {
        if (gem == null) return;
        if (TryStash(gem)) return; // room in the pouch: nothing's lost

        GameObject container = GameObject.Find("Reward_Gem_Container");
        if (container == null)
        {
            Debug.LogWarning($"[InventoryManager] Nowhere to put '{gem.name}' - no Reward_Gem_Container.");
            return;
        }

        gem.parentAfterDrag = container.transform;
        gem.transform.SetParent(container.transform);

        RectTransform gemRect = gem.GetComponent<RectTransform>();
        if (gemRect != null && RewardMenuManager.Instance != null)
            gemRect.anchoredPosition = RewardMenuManager.Instance.CalculateSafeScatterPoint(gemRect);

        gem.ReturnToInventory();
        AnimateSingleGemDrop(gem);
    }

    /// <param name="tier">0 = the gem's own tier; higher arrives already upgraded (a worn accessory's gift).</param>
    public bool AutoSlotSkillGem(GameObject skillGemPrefab, int tier = 0)
    {
        GauntletManager primaryManager = primaryGauntlet.GetComponentInChildren<GauntletManager>();
        if (primaryManager != null && primaryManager.SkillSlot != null)
        {
            SkillSlotManager skillSlot = primaryManager.SkillSlot.GetComponent<SkillSlotManager>();
            // GetEquippedSkillGem checks the hierarchy, so a slot the player emptied is correctly
            // seen as free. CurrentSkillGem alone would still report the removed gem.
            if (skillSlot != null && skillSlot.GetEquippedSkillGem() == null)
            {
                GameObject newGem = Instantiate(skillGemPrefab);
                DraggableGem gemScript = newGem.GetComponent<DraggableGem>();
                if (tier > 1) gemScript.Tier = tier;
                gemScript.parentAfterDrag = skillSlot.transform;
                skillSlot.SlotSkillGem(gemScript);
                
                PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
                if (stats != null) stats.SyncWithUI(primaryGauntlet, secondaryGauntlet);
                
                return true; 
            }
        }

        GauntletManager secondaryManager = secondaryGauntlet.GetComponentInChildren<GauntletManager>();
        if (secondaryManager != null && secondaryManager.SkillSlot != null)
        {
            SkillSlotManager skillSlot = secondaryManager.SkillSlot.GetComponent<SkillSlotManager>();
            // GetEquippedSkillGem checks the hierarchy, so a slot the player emptied is correctly
            // seen as free. CurrentSkillGem alone would still report the removed gem.
            if (skillSlot != null && skillSlot.GetEquippedSkillGem() == null)
            {
                GameObject newGem = Instantiate(skillGemPrefab);
                DraggableGem gemScript = newGem.GetComponent<DraggableGem>();
                if (tier > 1) gemScript.Tier = tier;
                gemScript.parentAfterDrag = skillSlot.transform;
                skillSlot.SlotSkillGem(gemScript);
                
                PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
                if (stats != null) stats.SyncWithUI(primaryGauntlet, secondaryGauntlet);

                return true;
            }
        }

        return false;
    }

    // --- SMART DESCRIPTION UI ---

    public void SetHoveredGem(DraggableGem gem, bool isHovering)
    {
        if (isHovering) _hoveredGem = gem;
        else if (_hoveredGem == gem) _hoveredGem = null;
        RefreshDescriptionPanel();
    }

    public void SetFocusedGem(DraggableGem gem, bool isFocused)
    {
        if (isFocused) 
        {
            _focusedGem = gem;
            _lastSelectedGem = gem;
        }
        else if (_focusedGem == gem) 
        {
            _focusedGem = null;
        }
        RefreshDescriptionPanel();
    }

    // Normally the gem card sits in the bottom-right corner. While a new gauntlet is waiting for the player to
    // choose, that corner holds the Replace/Discard buttons and the card ended up underneath them, so for that
    // moment it moves to the empty strip on the left of the gauntlet.

    private void PlaceDescriptionCard()
    {
        if (descriptionBoxAnchor == null) return;

        var card = (RectTransform)descriptionBoxAnchor.transform;
        Rect screen = ((RectTransform)transform).rect;
        bool rewardBoard = !_isReplaceUIPending && RewardMenuManager.Instance != null && RewardMenuManager.Instance.IsRewardModeActive();

        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = rewardBoard ? new Vector2(540f, 312f) : new Vector2(300f, 540f);
        // Over the reward board: the right-hand corner, under the pouch, running off the board's edge. Otherwise standing
        // up the left side, clear of the diagonal hand's fingers; during a swap the bar takes the bottom of the screen, so
        // it shrinks and sits just above that.
        float scale = _isReplaceUIPending ? 0.85f : 1f;
        float bottom = _isReplaceUIPending ? -298f : screen.yMin + 8f;
        float x = rewardBoard ? screen.xMax + 176f - card.sizeDelta.x * 0.5f : screen.xMin + card.sizeDelta.x * scale * 0.5f + 8f;
        card.localScale = new Vector3(scale, scale, 1f);
        card.anchoredPosition = new Vector2(x, bottom + card.sizeDelta.y * scale * 0.5f);
        LayOutGemCard();
    }

    public void RefreshDescriptionPanel()
    {
        // If the Gem Menu is open, freeze the panel so the description doesn't vanish!
        if (GemPopupMenu.Instance != null && GemPopupMenu.Instance.gameObject.activeInHierarchy) return;

        // Prioritize mouse hover. If no mouse hover, fall back to controller focus.
        DraggableGem targetGem = _hoveredGem != null ? _hoveredGem : _focusedGem;

        PlaceDescriptionCard();

        if (targetGem != null)
        {
            descriptionBoxAnchor.gameObject.SetActive(true);
            if (detailCanvasGroup != null) detailCanvasGroup.alpha = 1f;

            detailNameText.text = targetGem.gemName.GetLocalizedString();
            if (detailTierText != null)
            {
                string kind = targetGem.LinkedGemData != null
                    ? MetaUi.L(targetGem.LinkedGemData.gemType == GemType.Skill ? "Meta_Comp_SkillGem" : "Meta_Comp_StatGem") : "";
                detailTierText.text = GemTierInfo.Label(targetGem.Tier) + "   <color=#8E7464>" + kind + "</color>";
                detailTierText.color = GemTierInfo.TierGlow(targetGem.Tier);
            }
            detailDescriptionText.text = targetGem.gemDescription.GetLocalizedString();
            if (detailIcon != null)
            {
                detailIcon.sprite = targetGem.gemIcon;
                detailIcon.color = Color.white;
                detailIcon.preserveAspect = true;
            }
        }
        else
        {
            // Nothing is hovered or focused, completely hide the panel!
            descriptionBoxAnchor.gameObject.SetActive(false);
            if (detailCanvasGroup != null) detailCanvasGroup.alpha = 0f;
        }
    }
}