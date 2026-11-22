using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject mainMenuPanel;
    public GameObject settingsPanel;

    [Header("Checkpoint Resuming")]
    [Tooltip("New Game: hook its OnClick to OnNewRunClicked. Always shown; it erases the old game (after asking) and plays the prologue.")]
    public Button newRunButton;

    [Tooltip("Continue: hook its OnClick to OnPlayClicked. Greyed out when no game has been started.")]
    public Button continueButton;

    [Tooltip("Optional label showing which level the saved run is in.")]
    public TMPro.TMP_Text saveSummaryText;

    [Header("Settings Connection")]
    public SettingsTabManager settingsTabManager;

    [Header("Focus Management")]
    [Tooltip("Drag your Main Menu 'Play' Button here so the controller knows where to return!")]
    public GameObject firstMainMenuButton;

    [Header("Hell Menu")]
    [Tooltip("The title screen in the pause menu's style. Clear it to go back to the old menu below.")]
    public MainMenuStyle hellMenu;

    [Tooltip("The old menu's background and logo, off while the hell menu is used.")]
    public GameObject[] oldLook;

    [Header("Transition")]
    [Tooltip("Full-screen black overlay (CanvasGroup) that fades in when Play / New Run is pressed.")]
    public CanvasGroup fadeOverlay;
    public float fadeDuration = 0.9f;

    private bool _isUsingGamepad = false;
    private bool _isLeaving = false;

    private void Start()
    {
        // Gameplay leaves the cursor hidden and locked. Anything that reaches the menu without
        // going through the pause menu's ReturnToMainMenu - a level portal, for instance - used to
        // arrive with no cursor at all and nothing the player could click.
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (hellMenu != null)
        {
            mainMenuPanel.SetActive(false);
            foreach (GameObject old in oldLook) if (old != null) old.SetActive(false);
            settingsPanel.SetActive(false);
            mainMenuPanel = hellMenu.Column;
            StartCoroutine(OpenHellMenu());
            return;
        }

        // Ensure the correct panels are active on startup
        mainMenuPanel.SetActive(true);
        settingsPanel.SetActive(false);

        RefreshCheckpointUI();

        // Do a quick check on start
        if (Gamepad.current != null)
        {
            _isUsingGamepad = true;
            if (firstMainMenuButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(firstMainMenuButton);
            }
        }
        else if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null); // Keep it clean for mouse users!
        }
    }

    private System.Collections.IEnumerator OpenHellMenu()
    {
        yield return UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation; // its lines are written on opening
        for (float waited = 0f; hellMenu.Font != MetaUi.Font && waited < 1f; waited += Time.unscaledDeltaTime) yield return null; // in the language's font
        hellMenu.Open(CanContinue);
    }

    private void Update()
    {
        if (hellMenu != null) return; // it keeps its own line selected

        // 1. Switch TO Gamepad
        if (Gamepad.current != null && Gamepad.current.wasUpdatedThisFrame)
        {
            if (!_isUsingGamepad)
            {
                _isUsingGamepad = true;

                // Only snap focus to the Play button if we are looking at the Main Menu
                if (mainMenuPanel.activeSelf && firstMainMenuButton != null && EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                    EventSystem.current.SetSelectedGameObject(firstMainMenuButton);
                }
            }
        }
        // 2. Switch TO Keyboard/Mouse
        else if ((Keyboard.current != null && Keyboard.current.wasUpdatedThisFrame) ||
                 (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 0.1f))
        {
            if (_isUsingGamepad)
            {
                _isUsingGamepad = false;

                // Instantly drop the highlight so it doesn't bother mouse users
                if (mainMenuPanel.activeSelf && EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
            }
        }
    }

    /// <summary>
    /// Continue: back to wherever the player left off. A run's checkpoint if there is one; otherwise the Library, once
    /// it has been reached; otherwise the tutorial they walked out of. Never the prologue.
    /// </summary>
    public void OnPlayClicked()
    {
        Time.timeScale = 1f;
        FadeThen(Continue);
    }

    private void Continue()
    {
        if (HasCheckpoint)
        {
            // ResumeFromCheckpoint loads the saved scene itself and re-adopts the run ID,
            // so the telemetry run is continued rather than restarted.
            if (SaveManager.Instance.ResumeFromCheckpoint()) return;

            // The save turned out to be unreadable, so fall through to the Library.
            Debug.LogWarning("[MainMenu] The checkpoint could not be resumed. Going to the Library instead.");
        }

        if (MetaProgress.LibraryReached) { MetaFlow.GoToHub(); return; }
        LoadTutorial();
    }

    /// <summary>
    /// New Game: a true one. If there is a game already it asks first, then erases all of it (keeping a backup) and
    /// tells the story from the prologue. Hook this to the New Game button's OnClick.
    /// </summary>
    public void OnNewRunClicked()
    {
        if (_isLeaving) return;
        if (!MetaProgress.HasGame && !HasCheckpoint) { FadeThen(BeginNewGame); return; }

        ConfirmDialog.Ask(MetaUi.L("Meta_NewGame_Title"), MetaUi.L("Meta_NewGame_Body"),
            MetaUi.L("Meta_NewGame_Yes"), MetaUi.L("Meta_NewGame_No"), () => FadeThen(BeginNewGame));
    }

    private static bool HasCheckpoint => SaveManager.Instance != null && SaveManager.Instance.HasSave;

    /// <summary>There is something for Continue to go back to.</summary>
    public static bool CanContinue => HasCheckpoint || MetaProgress.HasGame;

    // Fades the screen to black, then runs the action that loads the next scene.
    private void FadeThen(System.Action load)
    {
        if (_isLeaving) return;
        _isLeaving = true;

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        if (fadeOverlay == null) { load(); return; }

        fadeOverlay.transform.SetAsLastSibling();
        fadeOverlay.blocksRaycasts = true; // no more clicks while leaving
        if (hellMenu != null)
        {
            hellMenu.PlayOut(() => { fadeOverlay.alpha = 1f; load(); });
            return;
        }
        fadeOverlay.DOFade(1f, fadeDuration).SetEase(Ease.InOutSine).SetUpdate(true).OnComplete(() => load());
    }

    private void BeginNewGame()
    {
        if (!MetaProgress.NewGame()) // couldn't back the old game up, so it was left alone
        {
            _isLeaving = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            return;
        }
        if (RunTracker.Instance != null) RunTracker.Instance.Forget(); // a run walked out of belongs to the erased game
        MetaFlow.WipeRun(); // and so does its checkpoint: quitting during the prologue must not bring it back
        StoryDialogue.NewRun();
        if (MetricsTracker.Instance != null) MetricsTracker.Instance.StartNewRun();
        Time.timeScale = 1f;

        // The prologue, over the faded-out menu: the night Hell took the knight's family and his sword shattered.
        // It ends by falling into the pit, and the tutorial opens on him falling.
        StoryDialogue.Tell(LoadTutorial, "Story_Pro_03", new Vector2(0.5f, 0.33f),
            ("Story_Pro_01", Speaker.Narrator),
            ("Story_Pro_02", Speaker.Narrator),
            ("Story_Pro_03", Speaker.Narrator),
            ("Story_Pro_04", Speaker.Narrator),
            ("Story_Pro_05", Speaker.Narrator),
            ("Story_Pro_06", Speaker.Narrator),
            ("Story_Pro_07", Speaker.Narrator));
    }

    private static void LoadTutorial()
    {
        // The Backpack outlives the trip to the menu: without this, the last session's gauntlets and gems
        // would come along into the tutorial.
        MetaFlow.WipeRun();
        StoryDialogue.NewRun();
        Time.timeScale = 1f;
        ArrivalTutorial.ReplayFromMenu = false;
        SceneManager.LoadScene(ArrivalTutorial.SceneName);
    }

    /// <summary>
    /// Greys out Continue when no game has been started: there is nothing to continue, and New Game is the way in.
    /// Greyed rather than hidden, so the buttons don't leave a gap. A gamepad skips it.
    /// </summary>
    public void RefreshCheckpointUI()
    {
        bool hasSave = CanContinue;

        if (continueButton != null)
        {
            continueButton.interactable = hasSave;

            // The menu's buttons show their frame only on hover; disabled would show it half-faded.
            ColorBlock colors = continueButton.colors;
            colors.disabledColor = colors.normalColor;
            continueButton.colors = colors;

            CanvasGroup look = continueButton.GetComponent<CanvasGroup>();
            if (look == null) look = continueButton.gameObject.AddComponent<CanvasGroup>();
            look.alpha = hasSave ? 1f : 0.35f;
        }

        if (saveSummaryText != null)
        {
            GameSaveData save = HasCheckpoint ? SaveManager.Instance.PeekSave() : null;
            saveSummaryText.gameObject.SetActive(save != null);
            if (save != null) saveSummaryText.text = save.GetSummary();
        }
    }

    public void OnSettingsClicked()
    {
        mainMenuPanel.SetActive(false);
        settingsPanel.SetActive(true);

        if (settingsTabManager != null)
        {
            settingsTabManager.InitializeSettingsMenu();
        }
    }

    public void OnTutorialClicked()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        // The tutorial again, on its own: its portal leads back here instead of into a run.
        ArrivalTutorial.ReplayFromMenu = true;
        FadeThen(() => SceneManager.LoadScene(ArrivalTutorial.SceneName));
    }
    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
        mainMenuPanel.SetActive(true);
        if (hellMenu != null) { hellMenu.Return(); return; }

        // THE FIX: When returning to the Main Menu, ONLY grab focus back if they are using a controller!
        if (_isUsingGamepad && firstMainMenuButton != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(firstMainMenuButton);
        }
        else if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void OnQuitClicked()
    {
        Debug.Log("Quitting Game...");
        Application.Quit();
    }
}