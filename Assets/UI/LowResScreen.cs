using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The game is drawn into a small render texture and shown through this RawImage. The texture is
/// authored 16:9, which left black bars on 4:3, 16:10 or ultrawide screens that full-screen effects
/// spilled into. This keeps the texture's height (so the pixel size stays the same) and widens or
/// narrows it to the screen's shape, then stretches the image over the whole screen.
/// </summary>
[RequireComponent(typeof(RawImage))]
public class LowResScreen : MonoBehaviour
{
    // Shared by every level's canvas: the camera that draws into it survives scene loads.
    private static RenderTexture _authored;
    private static RenderTexture _fitted;

    private RawImage _image;

    private void Awake()
    {
        _image = GetComponent<RawImage>();
        if (_authored == null) _authored = _image.texture as RenderTexture;

        RectTransform rect = _image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
    }

    private void LateUpdate()
    {
        if (_authored == null) return;

        int height = _authored.height;
        int width = Mathf.Max(1, Mathf.RoundToInt(height * (float)Screen.width / Screen.height));

        if (_fitted == null || _fitted.width != width || _fitted.height != height)
        {
            RenderTexture old = _fitted;

            RenderTextureDescriptor desc = _authored.descriptor;
            desc.width = width;
            desc.height = height;
            _fitted = new RenderTexture(desc)
            {
                name = _authored.name + " (fitted)",
                filterMode = _authored.filterMode,
                wrapMode = _authored.wrapMode
            };
            _fitted.Create();

            DrawInto(_fitted);
            if (old != null)
            {
                old.Release();
                Destroy(old);
            }
        }

        if (_image.texture != _fitted) _image.texture = _fitted;
        DrawInto(_fitted);
    }

    // Whichever camera is the player's, whatever its scene set it up to draw into: Hell's had no target at all, so a run
    // resumed there (where that camera is the one that's kept) was drawn at full resolution, with no filter.
    private static void DrawInto(RenderTexture target)
    {
        Camera cam = PlayerCamera.Instance != null ? PlayerCamera.Instance.cameraObject : null;
        if (cam == null || cam.targetTexture == target) return;
        cam.targetTexture = target;
        cam.ResetAspect();
    }
}
