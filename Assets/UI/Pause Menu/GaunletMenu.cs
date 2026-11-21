using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class GauntletMenu : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private RectTransform gauntletImage;
    [SerializeField] private GameObject menuCanvas;
    [SerializeField] private Button firstSelectedButton;
    [SerializeField] private SettingsTabManager settingsTabManager;

    [Header("Buttons for Navigation")]
    [Tooltip("Order: Resume, Setting, Main Menu, Quit")]
    [SerializeField] private List<Button> menuButtons;

    [Header("Input References")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private InputActionReference inventoryToggleAction;
    private InputActionMap _playerMap;
    private InputActionMap _uiMap;
    private InputAction _pauseAction;

    [Header("Intro Animation")]
    [SerializeField] private float slideDuration = 0.6f;
    [SerializeField] private Ease slideEase = Ease.OutBack;

    [Header("Button Breathing")]
    [SerializeField] private float breathScale = 1.05f;
    [SerializeField] private float breathSpeed = 1.5f;

    [Header("Settings Transition")]
    [SerializeField] private RectTransform settingsPanel;
    [SerializeField] private CanvasGroup mainButtonsGroup;

    [Header("Character Menu References")]
    [SerializeField] private GameObject characterScreenRoot;

    [Header("Hell pause menu")]
    [Tooltip("The hell-themed menu (Tools > Lobby > Build Pause Menu). Leave empty to bring the old card back: it's " +
             "still here, only switched off.")]
    [SerializeField] private PauseMenuStyle hellMenu;
    private bool Hell => hellMenu != null;

    private bool _isPaused = false;
    private Vector2 _centerPosition = Vector2.zero;
    private float _offscreenPosX;
    private Dictionary<RectTransform, Vector3> _originalButtonScales = new Dictionary<RectTransform, Vector3>();

    private void Awake()
    {
        _playerMap = inputActions.FindActionMap("Player");
        _uiMap = inputActions.FindActionMap("UI");
        _pauseAction = _playerMap.FindAction("Pause");

        // Hand the map to the gate so every menu suspends and restores the same one.
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RegisterPlayerMap(_playerMap);

        _offscreenPosX = -Screen.width;

        // Collect all buttons including Restart for the animation
        List<Button> allButtons = new List<Button>(menuButtons);

        foreach (var btn in allButtons)
        {
            RectTransform rect = btn.GetComponentInChildren<Text>()?.rectTransform ?? btn.GetComponent<RectTransform>();
            if (rect != null) _originalButtonScales[rect] = rect.localScale;
        }

        menuCanvas.SetActive(false);
        settingsPanel.gameObject.SetActive(false);
        gauntletImage.anchoredPosition = new Vector2(_offscreenPosX, 0);

        // The hell menu stands in for the old card (kept, switched off): its first line, its button group.
        // (Its own red wash replaces the old card's near-black dim, so the frozen game shows through.)
        if (Hell)
        {
            gauntletImage.gameObject.SetActive(false);
            hellMenu.gameObject.SetActive(true);
            firstSelectedButton = hellMenu.FirstButton;
            mainButtonsGroup = hellMenu.Group;
            if (menuCanvas.TryGetComponent(out Image dim)) dim.enabled = false;
        }

        // The Restart button: the one in this menu's button group that calls RestartGame.
        foreach (Button b in menuCanvas.GetComponentsInChildren<Button>(true))
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                if (b.onClick.GetPersistentMethodName(i) == nameof(RestartGame) && b.transform.parent.GetComponent<LayoutGroup>() != null)
                    _restartButton = b;
        if (_restartButton != null)
            foreach (Button b in _restartButton.transform.parent.GetComponentsInChildren<Button>(true))
                _navigation[b] = b.navigation;
    }

    private Button _restartButton;
    private readonly Dictionary<Button, Navigation> _navigation = new Dictionary<Button, Navigation>();

    // There's nothing to restart in the Library: the button goes, and the pad steps over the gap it leaves.
    private void ShowRestart(bool show)
    {
        if (_restartButton == null) return;
        _restartButton.gameObject.SetActive(show);
        Navigation skip = _restartButton.navigation;
        foreach (var pair in _navigation)
        {
            Navigation nav = pair.Value;
            if (!show && nav.mode == Navigation.Mode.Explicit)
            {
                if (nav.selectOnDown == _restartButton) nav.selectOnDown = skip.selectOnDown;
                if (nav.selectOnUp == _restartButton) nav.selectOnUp = skip.selectOnUp;
            }
            pair.Key.navigation = nav;
        }
    }

    private void OnEnable()
    {
        _pauseAction.Enable();
        _pauseAction.performed += OnPausePerformed;
        if (inventoryToggleAction != null) inventoryToggleAction.action.Enable(); 
    }

    private void OnDisable()
    {
        _pauseAction.Disable();
        _pauseAction.performed -= OnPausePerformed;
        if (inventoryToggleAction != null) inventoryToggleAction.action.Disable();
    }

    private void Update()
    {
        if (characterScreenRoot != null && characterScreenRoot.activeSelf)
        {
            if (InventoryKeyPressed() && InventoryManager.Instance != null) InventoryManager.Instance.CloseFromInventoryKey();
        }
        else if (inventoryToggleAction != null && inventoryToggleAction.action.WasPressedThisFrame())
        {
            // Block inventory toggle if we are choosing a gauntlet reward
            if (GauntletChoiceUI.Instance != null && GauntletChoiceUI.Instance.gameObject.activeInHierarchy) return;
            if (ShrineUpgradeUI.IsOpen) return;

            if (!_isPaused && characterScreenRoot != null)
            {
                OpenInventoryOnly();
            }
        }

        if (!_isPaused || ConfirmDialog.Busy) return;

        bool mouseMoved = Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 0.1f;
        bool keyboardPressed = Keyboard.current != null &&
                           Keyboard.current.anyKey.wasPressedThisFrame &&
                           !Keyboard.current.escapeKey.wasPressedThisFrame;

        if (mouseMoved || keyboardPressed)
        {
            ShowCursor();

            if (EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        if (Gamepad.current != null)
        {
            // NEW: We added the upgradePanel check here so the Pause Menu ignores the East Button if you are upgrading!
            if (Gamepad.current.buttonEast.wasPressedThisFrame &&
                !settingsPanel.gameObject.activeSelf &&
                !characterScreenRoot.activeSelf)
            {
                ResumeGame();
                return;
            }

            bool stickMoved = Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.5f;
            bool dpadPressed = Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.5f;

            if (stickMoved || dpadPressed)
            {
                HideCursor();

                if (EventSystem.current.currentSelectedGameObject == null)
                {
                    // Context-aware selection
                    if (settingsPanel.gameObject.activeSelf)
                        settingsTabManager.FocusCurrentTab();
                    else if (characterScreenRoot.activeSelf)
                    {
                        // NEW: Do nothing! We are in the upgrade menu, so don't steal focus.
                    }
                    else if (firstSelectedButton != null)
                        EventSystem.current.SetSelectedGameObject(firstSelectedButton.gameObject);
                }
            }
        }
    }

    // The Player map is off while the screen is up, so the action can't fire: read its bound keys directly, which
    // follows rebinding. Keyboard only, because the controller's binding (D-pad up) navigates the screen.
    private bool InventoryKeyPressed()
    {
        if (inventoryToggleAction == null) return false;

        foreach (InputControl control in inventoryToggleAction.action.controls)
        {
            if (control.device is Keyboard && control is ButtonControl key && key.wasPressedThisFrame) return true;
        }

        return false;
    }

    private void ShowCursor()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None; // Allows mouse to move freely
    }

    private void HideCursor()
    {
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked; // Centers and hides the cursor to avoid accidental hovers
    }

    private void OnPausePerformed(InputAction.CallbackContext context)
    {
        // --- ADD THIS GATEKEEPER ---
        // If the Gauntlet Choice UI is open, completely ignore the Escape key here!
        if (GauntletChoiceUI.Instance != null && GauntletChoiceUI.Instance.gameObject.activeInHierarchy)
        {
            return;
        }

        // The shrine screen and the give-up question handle their own Escape.
        if (ShrineUpgradeUI.IsOpen || ConfirmDialog.Busy) return;

        if (characterScreenRoot != null && characterScreenRoot.activeSelf)
        {
            return;
        }

        if (!_isPaused)
        {
            PauseGame();
        }
        else
        {
            // Back button logic: Close settings if open
            if (settingsPanel.gameObject.activeSelf)
            {
                CloseSettings();
            }
            // This allows your InventoryManager.cs to safely handle the Escape key instead.
            else if (characterScreenRoot != null && characterScreenRoot.activeSelf) // UPDATE HERE
            {
                return;
            }
            // If no menus are open, resume the game.
            else
            {
                ResumeGame();
            }
        }
    }

    public void PauseGame()
    {
        _isPaused = true;
        if (Hell) MetaSounds.Play(MetaSounds.PauseOpen);
        else UiSfxListener.PlayMenuSound("event:/UI/UI_Open");
        Time.timeScale = 0f;
        menuCanvas.SetActive(true);
        ShowRestart(SceneManager.GetActiveScene().name != LobbyDirector.SceneName);

        // Reset main buttons interactability in case we were in character screen
        if (mainButtonsGroup != null)
        {
            mainButtonsGroup.interactable = true;
            mainButtonsGroup.blocksRaycasts = true;
        }

        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.Suspend(this);
        else _playerMap.Disable();

        _uiMap.Enable();
        _pauseAction.Enable();

        if (InputHelper.IsGamepadLastUsed() && firstSelectedButton != null)
        {
            EventSystem.current.SetSelectedGameObject(firstSelectedButton.gameObject);
        }

        gauntletImage.DOKill();
        StopAllBreathingAnimations(); // Clean up previous animations

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (Hell)
        {
            hellMenu.Open();
            return;
        }

        gauntletImage.anchoredPosition = new Vector2(_offscreenPosX, 0);
        gauntletImage.DOAnchorPos(_centerPosition, slideDuration)
            .SetEase(slideEase)
            .SetUpdate(true)
            .OnComplete(StartBreathing);
    }

    public void ResumeGame()
    {
        _isPaused = false;
        _inventoryOnlyOpen = false;
        if (Hell) MetaSounds.Play(MetaSounds.PauseClose);
        else UiSfxListener.PlayMenuSound("event:/UI/UI_Close");
        //_uiMap.Disable();

        // Waits for the closing press to be released before gameplay input comes back.
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RestoreWhenReleased(this);
        else _playerMap.Enable();

        // Ensure sub-menus are closed and buttons re-enabled
        CloseUpgradeMenu();

        // Lock cursor after pressing Esc
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (Hell)
        {
            hellMenu.Close(AfterClose);
            return;
        }

        Sequence exitSequence = DOTween.Sequence();
        exitSequence.Join(gauntletImage.DOAnchorPos(new Vector2(_offscreenPosX, 0), slideDuration * 0.8f).SetEase(Ease.InBack));
        exitSequence.Join(gauntletImage.DORotate(Vector3.zero, slideDuration * 0.8f).SetEase(Ease.InBack));

        exitSequence.SetUpdate(true);
        exitSequence.OnComplete(AfterClose);
    }

    private void AfterClose()
    {
        menuCanvas.SetActive(false);
        settingsPanel.gameObject.SetActive(false);

        // This lands a moment after Resume was pressed, by which point another menu (a
        // reward screen, say) may already be open. Unfreezing time under it would let the game
        // run behind the menu, so only restore it if nothing else is holding input.
        bool anotherMenuOpen = GameplayInputGate.Instance != null &&
                               GameplayInputGate.Instance.IsSuspended;

        if (!anotherMenuOpen) Time.timeScale = 1f;
    }

    private void StartBreathing()
    {
        foreach (var rect in _originalButtonScales.Keys)
        {
            if (rect == null) continue;
            Vector3 targetScale = _originalButtonScales[rect] * breathScale;

            rect.DOScale(targetScale, breathSpeed)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }
    }

    private void StopAllBreathingAnimations()
    {
        foreach (var rect in _originalButtonScales.Keys)
        {
            if (rect != null)
            {
                rect.DOKill();
                rect.localScale = _originalButtonScales[rect];
            }
        }
    }

    public void OpenSettings()
    {
        EventSystem.current.SetSelectedGameObject(null);

        menuCanvas.SetActive(false);

        ShowSettingsPanel();

        if (Gamepad.current != null && settingsTabManager != null)
        {
            settingsTabManager.InitializeSettingsMenu();
        }
    }

    private void ShowSettingsPanel()
    {
        settingsPanel.gameObject.SetActive(true);

        settingsPanel.anchoredPosition = Vector2.zero;

        settingsPanel.localScale = Vector3.one * 0.8f;

        // 3. DOTWEEN: Pop the scale up to 1 for a juicy entrance!
        settingsPanel.DOScale(Vector3.one, 0.4f)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);
    }

    public void CloseSettings()
    {
        UiSfxListener.PlayMenuSound("event:/UI/UI_Back");

        settingsPanel.DOScale(Vector3.one * 0.8f, 0.3f)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(() => {
                settingsPanel.gameObject.SetActive(false);

                menuCanvas.SetActive(true);
                if (Hell) hellMenu.Open();
                else StartBreathing();

                if (InputHelper.IsGamepadLastUsed() && firstSelectedButton != null)
                {
                    EventSystem.current.SetSelectedGameObject(firstSelectedButton.gameObject);
                }
            });
    }


    public bool IsPaused => _isPaused;

    /// <summary>The player has stopped the game: the pause menu, or the inventory opened with its hotkey.</summary>
    public bool IsMenuOpen => _isPaused || _inventoryOnlyOpen;
    private bool _inventoryOnlyOpen;

    // Inventory hotkey path: freezes the game but never shows the pause menu.
    private void OpenInventoryOnly()
    {
        _inventoryOnlyOpen = true;
        GauntletScreenFx.Open(characterScreenRoot);
        UiSfxListener.PlayMenuSound("event:/UI/UI_Open");
        Time.timeScale = 0f;
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.Suspend(this);
        else _playerMap.Disable();
        ShowCursor();
    }

    // Counterpart of OpenInventoryOnly, also used when the inventory closes without the pause menu open.
    public void CloseInventoryOnly()
    {
        _inventoryOnlyOpen = false;
        GauntletScreenFx.Close(characterScreenRoot);
        UiSfxListener.PlayMenuSound("event:/UI/UI_Close");
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RestoreWhenReleased(this);
        else _playerMap.Enable();

        HideCursor();
        if (GameplayInputGate.Instance == null || !GameplayInputGate.Instance.IsSuspended) Time.timeScale = 1f;
    }

    // Call this from the Pause Menu's "Upgrade/Character" Button OnClick()
    public void OpenUpgradeMenu()
    {
        GauntletScreenFx.Open(characterScreenRoot);
        mainButtonsGroup.interactable = false;
        mainButtonsGroup.blocksRaycasts = false;
    }

    public void CloseUpgradeMenu()
    {
        if (characterScreenRoot != null)
        {
            GauntletScreenFx.Close(characterScreenRoot);
        }

        if (mainButtonsGroup != null)
        {
            mainButtonsGroup.interactable = true;
            mainButtonsGroup.blocksRaycasts = true;
        }

        if (InputHelper.IsGamepadLastUsed() && firstSelectedButton != null)
        {
            EventSystem.current.SetSelectedGameObject(firstSelectedButton.gameObject);
        }
    }
    
    /// <summary>
    /// In a run, Restart means giving it up: asked first, then the run ends as a loss (its Soul Ink is kept, its gear
    /// and Obols aren't) and the knight goes back to the Library. Anywhere else it just reloads the place.
    /// </summary>
    public void RestartGame()
    {
        if (RunTracker.LevelDepth(SceneManager.GetActiveScene().name) == 0)
        {
            CleanupTweens();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            return;
        }

        ConfirmDialog.Ask(MetaUi.L("Meta_GiveUp_Title"), MetaUi.L("Meta_GiveUp_Body"), MetaUi.L("Meta_GiveUp_Yes"), MetaUi.L("Meta_GiveUp_No"), () =>
        {
            CleanupTweens();
            MetaFlow.RunLost();
            MetaFlow.GoToHub();
        });
    }
    public void ReturnToMainMenu() { CleanupTweens();  Time.timeScale = 1f; SceneManager.LoadScene("MainMenu"); ShowCursor(); }
    public void QuitGame() { Application.Quit(); }

    private void OnDestroy() { CleanupTweens(); }
    private void CleanupTweens()
    {
        // Kill the infinite breathing loops
        StopAllBreathingAnimations();

        // Kill any movement or rotation on the gauntlet image
        if (gauntletImage != null)
        {
            gauntletImage.DOKill();
        }

        // Kill any panel transitions
        if (settingsPanel != null)
        {
            settingsPanel.DOKill();
        }
        if (hellMenu != null) hellMenu.Kill();
    }

}