using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A currency on screen, bottom right: its coin and the total. Money in flight (see <see cref="InkDrops"/>) isn't
/// counted until it lands; then the number rolls up and the coin throbs. Two live in the HUD Canvas prefab (built by
/// Tools > Lobby > Build Ink Counter), and both hide with the HUD:
///  - Soul Ink, the meta currency: only in the Library, where it's spent.
///  - Obols, the run's money: in a level it shows when some lands (or a level starts) and fades a few seconds later;
///    in the Library it shows what the next run starts with (the Ferryman's Purse).
/// </summary>
public class InkCounter : MonoBehaviour
{
    public enum Currency { Ink, Obols }

    private static readonly List<InkCounter> All = new List<InkCounter>();
    private static readonly int[] PendingAmount = new int[2];

    [SerializeField] private Currency currency;
    [SerializeField] private GameObject content;   // everything that shows
    [SerializeField] private RectTransform drop;
    [SerializeField] private TMP_Text amount;
    [Tooltip("Shown under the coin in the Library only (\"next run\").")]
    [SerializeField] private TMP_Text caption;
    [Tooltip("Hidden whenever this is (the death screen hides the HUD). Found as the sibling named \"HUD\" if empty.")]
    [SerializeField] private GameObject hud;

    private const float ShowFor = 3.5f;
    private static readonly Color CalmInk = new Color(0.95f, 0.85f, 1f);
    private static readonly Color CalmGold = new Color(1f, 0.9f, 0.62f);
    private static readonly Color HotGold = new Color(1f, 0.75f, 0.25f);

    private CanvasGroup _fade;
    private float _shown, _pulse, _showUntil;
    private bool _inLobby, _inLevel;

    /// <summary>Money credited but still flying to the knight.</summary>
    public static void Pending(Currency c, int n) => PendingAmount[(int)c] += n;

    /// <summary>Some of it arrived: the counter shows (for a while, in a level) and throbs.</summary>
    public static void Land(Currency c, int n)
    {
        PendingAmount[(int)c] = Mathf.Max(0, PendingAmount[(int)c] - n);
        Flash(c);
        foreach (InkCounter k in All) if (k.currency == c) k._pulse = 1f;
    }

    /// <summary>Shows a currency's counter for a few seconds (a level starting, a room's pay).</summary>
    public static void Flash(Currency c, float seconds = ShowFor)
    {
        foreach (InkCounter k in All)
        {
            if (k.currency != c) continue;
            k._showUntil = Mathf.Max(k._showUntil, Time.unscaledTime + seconds);
        }
    }

    private void Awake()
    {
        if (hud == null && transform.parent != null)
        {
            Transform h = transform.parent.Find("HUD");
            if (h != null) hud = h.gameObject;
        }
        if (!content.TryGetComponent(out _fade)) _fade = content.AddComponent<CanvasGroup>();
        _fade.blocksRaycasts = false;
    }

    private void OnEnable()
    {
        All.Add(this);
        PendingAmount[(int)currency] = 0;
        string scene = SceneManager.GetActiveScene().name;
        _inLobby = scene == LobbyDirector.SceneName;
        _inLevel = RunTracker.LevelDepth(scene) > 0;
        _shown = Target();
        if (currency == Currency.Obols && _inLevel) _showUntil = Time.unscaledTime + 9f; // the purse, as a level starts (outlasting the arrival)

        // In the Library the two stack (Obols above Ink); in a level the Obols have the corner to themselves.
        var rt = (RectTransform)transform;
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, currency == Currency.Obols && _inLobby ? 196f : 90f);
        if (caption != null) caption.gameObject.SetActive(_inLobby && currency == Currency.Obols);
    }

    private void OnDisable() => All.Remove(this);

    private float Target()
    {
        if (currency == Currency.Ink) return Mathf.Max(0, MetaProgress.Ink - PendingAmount[0]);
        if (_inLobby) return AccessoryEffects.StartingObols();
        RunTracker run = RunTracker.Instance;
        return Mathf.Max(0, (run != null ? run.Obols : 0) - PendingAmount[1]);
    }

    private void Update()
    {
        bool hudUp = hud == null || hud.activeInHierarchy;
        bool wanted = currency == Currency.Ink
            ? _inLobby
            : _inLobby || (_inLevel && Time.unscaledTime < _showUntil);
        float alpha = hudUp && wanted ? 1f : 0f;
        _fade.alpha = Mathf.MoveTowards(_fade.alpha, alpha, Time.unscaledDeltaTime * (alpha > 0f ? 6f : 1.6f));
        bool show = alpha > 0f || _fade.alpha > 0.001f;
        if (content.activeSelf != show) content.SetActive(show);
        if (!show) return;

        float target = Target();
        _shown = Mathf.Abs(target - _shown) < 0.5f ? target : Mathf.Lerp(_shown, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        amount.text = Mathf.RoundToInt(_shown).ToString("N0");

        _pulse = Mathf.MoveTowards(_pulse, 0f, Time.unscaledDeltaTime * 4f);
        float s = 1f + 0.35f * _pulse * _pulse;
        drop.localScale = new Vector3(s, s, 1f);
        amount.color = currency == Currency.Ink
            ? Color.Lerp(CalmInk, InkDrops.InkHot, _pulse)
            : Color.Lerp(CalmGold, HotGold, _pulse);
    }
}
