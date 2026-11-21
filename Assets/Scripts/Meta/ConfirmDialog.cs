using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A yes / no question over whatever menu asked it (the pause menu's "give up this run?"): its own canvas on top, the
/// obsidian frame, No chosen by default and Esc / B for No. It leaves pausing to the menu underneath.
/// </summary>
public class ConfirmDialog : MonoBehaviour
{
    private static ConfirmDialog _instance;
    public static bool IsOpen => _instance != null && _instance.gameObject.activeSelf;

    /// <summary>Open, or closed this very frame: a menu underneath shouldn't take the same Back press too.</summary>
    public static bool Busy => IsOpen || _closedFrame == Time.frameCount;
    private static int _closedFrame = -1;

    private TMP_Text _title, _body, _yesLabel, _noLabel;
    private Button _yes, _no;
    private System.Action _onYes, _onNo;
    private GameObject _restoreSelection;
    private float _openedAt;

    public static void Ask(string title, string body, string yes, string no, System.Action onYes, System.Action onNo = null)
    {
        if (_instance == null) _instance = Build();
        ConfirmDialog d = _instance;
        d._title.text = title;
        d._body.text = body;
        d._yesLabel.text = yes;
        d._noLabel.text = no;
        d._onYes = onYes;
        d._onNo = onNo;
        d._restoreSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        d._openedAt = Time.unscaledTime;
        d.gameObject.SetActive(true);
        UiSfxListener.PlayMenuSound("event:/UI/UI_Open");
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(InputHelper.IsGamepadLastUsed() ? d._no.gameObject : null);
    }

    private static ConfirmDialog Build()
    {
        var go = new GameObject("[Confirm]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120; // over the pause menu
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var d = go.AddComponent<ConfirmDialog>();
        Image dim = MetaUi.Image("Dim", go.transform, null, Vector2.zero);
        MetaUi.Stretch(dim.rectTransform);
        dim.color = new Color(0.03f, 0f, 0.02f, 0.6f);
        dim.raycastTarget = true;

        Image frame = MetaUi.Image("Frame", dim.transform, MetaUi.Sprite("hell_frame"), new Vector2(900, 460));
        if (frame.sprite == null) frame.color = new Color(0.1f, 0.06f, 0.07f);
        d._title = MetaUi.Text("Title", frame.transform, new Vector2(0, 125), new Vector2(720, 70), 46, TextAlignmentOptions.Center);
        d._title.color = MetaUi.Gold;
        d._body = MetaUi.Text("Body", frame.transform, new Vector2(0, 25), new Vector2(680, 120), 25, TextAlignmentOptions.Center);
        d._body.color = MetaUi.Parchment;
        d._yes = MetaUi.Button("Yes", frame.transform, new Vector2(-160, -120), new Vector2(270, 80), "btn_seal", out d._yesLabel, 32);
        d._no = MetaUi.Button("No", frame.transform, new Vector2(160, -120), new Vector2(270, 80), "btn_paper", out d._noLabel, 32);
        d._noLabel.color = MetaUi.InkBrown;
        d._yes.onClick.AddListener(() => d.Answer(true));
        d._no.onClick.AddListener(() => d.Answer(false));
        go.SetActive(false);
        return d;
    }

    private void Answer(bool yes)
    {
        if (!gameObject.activeSelf) return;
        gameObject.SetActive(false);
        _closedFrame = Time.frameCount;
        UiSfxListener.PlayMenuSound(yes ? "event:/UI/UI_Click" : "event:/UI/UI_Back");
        if (!yes && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_restoreSelection);
        (yes ? _onYes : _onNo)?.Invoke();
    }

    private void Update()
    {
        if (Time.unscaledTime - _openedAt < 0.15f) return; // not the press that opened it
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                 || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back) Answer(false);
    }
}
