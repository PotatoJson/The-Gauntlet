using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// The card in the bottom-right corner when a track starts: "Now playing", the song, who it's by. It slides in from the
/// edge, the title pops, it holds, and it slides back out. The look is the prefab (Resources/UI/NowPlaying); LevelMusic
/// shows it.
/// </summary>
public class NowPlayingCard : MonoBehaviour
{
    [SerializeField] private RectTransform card;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image accent;
    [SerializeField] private TMP_Text label, title, artist;
    [Tooltip("How long it stays up, in seconds.")]
    [SerializeField] private float hold = 4f;

    private Vector2 _rest;
    private Sequence _show;

    private void Awake()
    {
        _rest = card.anchoredPosition;
        group.alpha = 0f;
    }

    public void Show(string song, string by)
    {
        _show?.Kill();
        var entry = LocalizationSettings.StringDatabase.GetTableEntry("UIStrings", "now_playing").Entry;
        label.text = entry != null ? entry.GetLocalizedString() : "Now playing";
        title.text = song;
        artist.text = by;

        float offscreen = _rest.x + card.rect.width + 80f;
        card.anchoredPosition = new Vector2(offscreen, _rest.y);
        group.alpha = 0f;
        title.transform.localScale = Vector3.one;
        Color lit = accent.color;
        lit.a = 1f;

        _show = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
            .Append(card.DOAnchorPosX(_rest.x, 0.55f).SetEase(Ease.OutBack))
            .Join(group.DOFade(1f, 0.3f))
            .Append(title.transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 6, 0.6f))
            .Join(accent.DOColor(Color.white, 0.12f).SetLoops(2, LoopType.Yoyo).From(lit))
            .AppendInterval(hold)
            .Append(card.DOAnchorPosX(offscreen, 0.45f).SetEase(Ease.InBack))
            .Join(group.DOFade(0f, 0.45f));
    }
}
