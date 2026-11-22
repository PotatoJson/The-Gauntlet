using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A label over something in the world (a prompt, an NPC's words), drawn at the screen's own resolution. The game is
/// rendered small for its pixel look, and text in it comes out too coarse to read in Chinese, Japanese or Korean; so
/// this moves what's under it onto the HUD canvas, just above the game's picture (under the HUD and every menu), and
/// keeps it over this point in the world. Without a low-res picture in the scene, the label stays where it was.
/// </summary>
public class WorldLabel : MonoBehaviour
{
    private const string GameImageTexture = "LowResFilter"; // a prefix: LowResScreen swaps in a copy, "LowResFilter (fitted)"

    private static RectTransform _layer;
    private RectTransform _holder;
    private bool _moved;

    private static RectTransform Layer
    {
        get
        {
            if (_layer != null) return _layer;
            foreach (RawImage image in FindObjectsByType<RawImage>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (image.texture == null || !image.texture.name.StartsWith(GameImageTexture)) continue;
                _layer = MetaUi.Rect("World Labels", image.transform.parent, Vector2.zero);
                var picture = image.rectTransform; // the same rectangle, so a place in the picture is the same place here
                _layer.anchorMin = picture.anchorMin;
                _layer.anchorMax = picture.anchorMax;
                _layer.pivot = picture.pivot;
                _layer.offsetMin = picture.offsetMin;
                _layer.offsetMax = picture.offsetMax;
                _layer.SetSiblingIndex(picture.GetSiblingIndex() + 1);
                break;
            }
            return _layer;
        }
    }

    private void Move()
    {
        _moved = true;
        if (Layer == null) return;
        var own = transform as RectTransform;
        _holder = MetaUi.Rect(name, Layer, own != null ? own.rect.size : Vector2.zero);
        while (transform.childCount > 0) transform.GetChild(0).SetParent(_holder, false);
        foreach (Transform t in _holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer.gameObject.layer;
    }

    private void OnEnable() { if (_holder != null) _holder.gameObject.SetActive(true); }
    private void OnDisable() { if (_holder != null) _holder.gameObject.SetActive(false); }
    private void OnDestroy() { if (_holder != null) Destroy(_holder.gameObject); }

    // Moved on the first late update: whoever owns the prompt looks for its text under it in Start.
    private void LateUpdate()
    {
        if (!_moved) Move();
        if (_holder != null) Place();
    }

    private void Place()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 at = cam.WorldToViewportPoint(transform.position);
        _holder.localScale = at.z > 0f ? Vector3.one : Vector3.zero; // behind the camera
        _holder.anchorMin = _holder.anchorMax = at;
        _holder.anchoredPosition = Vector2.zero;
    }
}
