using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A small ring by a hand that empties as something of that hand's (the Comet's dash) comes ready again, and jumps as it
/// does. The prefab is its look; PlayerCombat runs it.
/// </summary>
public class HandCooldownRing : MonoBehaviour
{
    [SerializeField] private Image _fill;       // radial, what's left
    [SerializeField] private CanvasGroup _group;
    [Tooltip("From the hand: behind him, and out to that hand's side")]
    [SerializeField] private float _behind = 0.22f, _aside = 0.2f, _up = 0.02f;
    [SerializeField] private float _popSeconds = 0.3f, _popScale = 1.7f;

    private Transform _hand, _body;
    private bool _right;
    private float _seconds, _left, _pop;
    private Color _colour;
    private Vector3 _size;

    private void Awake()
    {
        _size = transform.localScale;
        _group.alpha = 0f;
    }

    public void Run(Transform hand, Transform body, bool right, float seconds, Color colour)
    {
        _hand = hand;
        _body = body;
        _right = right;
        _seconds = _left = seconds;
        _colour = colour;
        _pop = 0f;
        _fill.color = colour;
        _group.alpha = 1f;
        transform.localScale = _size;
    }

    private void LateUpdate()
    {
        if (_hand == null || _group.alpha <= 0f) return;
        Camera view = Camera.main;
        if (view == null) return;
        // Always at his back, out past the gauntlet on its own side, whichever way the camera looks; turned to face it.
        transform.position = _hand.position - _body.forward * _behind + _body.right * (_right ? _aside : -_aside) + Vector3.up * _up;
        transform.rotation = view.transform.rotation;

        if (_left > 0f)
        {
            _left -= Time.deltaTime;
            _fill.fillAmount = Mathf.Clamp01(_left / _seconds);
            if (_left <= 0f) { _pop = _popSeconds; _fill.fillAmount = 1f; _fill.color = Color.Lerp(_colour, Color.white, 0.7f); }
            return;
        }
        // Ready: it jumps, bright, and is gone.
        _pop -= Time.deltaTime;
        float t = Mathf.Clamp01(_pop / _popSeconds);
        transform.localScale = _size * Mathf.Lerp(_popScale, 1f, t);
        _group.alpha = t;
    }
}
