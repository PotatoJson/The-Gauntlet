using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Something in the Library the knight can walk up to: the Scribe (the Codex), the Binder (accessories) or the
/// hellgate. In reach, the prompt shows and an NPC turns to him and says a line over its head; Interact opens its screen.
/// </summary>
public class LobbyInteractable : MonoBehaviour
{
    public enum Kind { Scribe, Binder, Gate, Compendium }

    public Kind kind;
    [SerializeField] private GameObject promptPrefab;
    [SerializeField] private float radius = 3.6f;
    [SerializeField] private float promptHeight = 3f;
    [Tooltip("Turned to face the knight while he's near (an NPC's model).")]
    [SerializeField] private Transform faceTowards;
    [SerializeField] private float bubbleHeight = 3.2f;

    private InputAction _interact;
    private Transform _player;
    private GameObject _prompt;
    private TMP_Text _promptText;
    private bool _inRange;
    private TMP_Text _bubble;
    private CanvasGroup _bubbleGroup;
    private Coroutine _speaking;
    private float _baseYaw;
    private static int _lineIndex;

    private void Start()
    {
        _interact = InputSystem.actions != null ? InputSystem.actions.FindAction("Interact") : null;
        if (faceTowards != null) _baseYaw = faceTowards.eulerAngles.y;
        if (promptPrefab != null)
        {
            _prompt = Instantiate(promptPrefab);
            _promptText = _prompt.GetComponentInChildren<TMP_Text>();
            _prompt.SetActive(false);
        }
        if (kind == Kind.Scribe || kind == Kind.Binder) BuildBubble();
    }

    private void OnDestroy()
    {
        if (_prompt != null) Destroy(_prompt);
    }

    private void BuildBubble()
    {
        var go = new GameObject("Says", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * bubbleHeight;
        go.AddComponent<WorldLabel>();

        Image strip = MetaUi.Image("Strip", go.transform, null, Vector2.zero);
        strip.color = new Color(0.05f, 0.015f, 0.03f, 0.62f);
        _bubbleGroup = strip.gameObject.AddComponent<CanvasGroup>();
        _bubbleGroup.alpha = 0f;
        _bubble = MetaUi.Text("Words", strip.transform, Vector2.zero, new Vector2(560f, 200f), 27f, TextAlignmentOptions.Center);
        _bubble.color = kind == Kind.Scribe ? new Color(1f, 0.75f, 0.45f) : new Color(1f, 0.88f, 0.6f);
        _bubble.text = "";
    }

    private void Update()
    {
        if (_player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }

        float distance = Vector3.Distance(Flat(transform.position), Flat(_player.position));
        bool inRange = distance <= radius && !MetaScreen.AnyOpen;
        if (inRange != _inRange)
        {
            _inRange = inRange;
            if (_prompt != null) _prompt.SetActive(inRange);
            if (inRange && _bubble != null) Say(NextLine());
        }

        if (_prompt != null && _inRange)
        {
            _prompt.transform.position = transform.position + Vector3.up * promptHeight;
            if (_promptText != null)
            {
                // Only the key for whatever he's holding (keyboard or pad), read every frame so it follows a switch.
                _promptText.text = MetaUi.L("Meta_Prompt_" + kind, ShrineInteractable.InteractKey(_interact));
            }
        }

        // An NPC turns to whoever comes near, and back to its post when they leave.
        if (faceTowards != null)
        {
            Vector3 to = Flat(_player.position - faceTowards.position);
            float target = distance < radius * 1.8f && to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(-to).eulerAngles.y : _baseYaw;
            Vector3 e = faceTowards.eulerAngles;
            e.y = Mathf.LerpAngle(e.y, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
            faceTowards.eulerAngles = e;
        }

        if (_inRange && _interact != null && _interact.WasPressedThisFrame() && Time.timeScale > 0f) Use();
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private void Use()
    {
        if (_prompt != null) _prompt.SetActive(false);
        _inRange = false;
        switch (kind)
        {
            case Kind.Scribe: CodexUI.Open(); break;
            case Kind.Binder: BinderyUI.Open(); break;
            case Kind.Compendium: CompendiumUI.Open(); break;
            case Kind.Gate: DescendUI.Open(() => GetComponent<GatePortal>()?.Descend()); break;
        }
    }

    private string NextLine()
    {
        string who = kind == Kind.Scribe ? "Scribe" : "Binder";
        // The first time, an introduction; after a run, a word about it; otherwise one of the idle lines.
        string metKey = "Meta_Met_" + who;
        if (!MetaProgress.Flag(metKey))
        {
            MetaProgress.SetFlag(metKey);
            return MetaUi.L("Meta_" + who + "_First");
        }
        if (MetaProgress.Runs > 0 && Random.value < 0.35f)
            return MetaUi.L("Meta_" + who + (MetaProgress.Wins > 0 && Random.value < 0.5f ? "_Won" : "_Died"));
        _lineIndex = (_lineIndex + 1 + Random.Range(0, 2)) % 4;
        return MetaUi.L("Meta_" + who + "_Hi_" + (_lineIndex + 1));
    }

    private void Say(string line)
    {
        if (_speaking != null) StopCoroutine(_speaking);
        _speaking = StartCoroutine(Speak(line));
    }

    private IEnumerator Speak(string line)
    {
        Speaker voice = kind == Kind.Scribe ? Speaker.Shrine : Speaker.Brutus; // an airy voice, and a gruff one
        _bubble.text = line;
        _bubble.fontSize = 27f * UiSize.Scale(UiSize.Kind.Subtitle);
        _bubble.maxVisibleCharacters = 0;
        ((RectTransform)_bubbleGroup.transform).sizeDelta = _bubble.GetPreferredValues(line, 560f * UiSize.Scale(UiSize.Kind.Subtitle), 0f) + new Vector2(28f, 14f);
        _bubbleGroup.alpha = 1f;
        for (int i = 0; i < line.Length; i++)
        {
            _bubble.maxVisibleCharacters = i + 1;
            StoryDialogue.Blip(voice, line, i);
            yield return new WaitForSeconds(0.028f);
        }
        yield return new WaitForSeconds(3.5f);
        for (float t = 1f; t > 0f; t -= Time.deltaTime * 2f)
        {
            _bubbleGroup.alpha = t;
            yield return null;
        }
        _bubbleGroup.alpha = 0f;
        _bubble.text = "";
        _speaking = null;
    }
}
