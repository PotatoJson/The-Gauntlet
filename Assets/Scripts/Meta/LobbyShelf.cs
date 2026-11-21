using UnityEngine;

/// <summary>
/// The Binder's wares over his counter: every accessory as a small floating charm, lit if owned, a dark shape if not,
/// the worn one riding higher with a glow.
/// </summary>
public class LobbyShelf : MonoBehaviour
{
    private static LobbyShelf _instance;
    private SpriteRenderer[] _charms;
    private Light _wornLight;

    public static void RefreshAll() { if (_instance != null) _instance.Refresh(); }

    private void Start()
    {
        _instance = this;
        int n = MetaCatalog.Accessories.Length;
        _charms = new SpriteRenderer[n];
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Charm " + MetaCatalog.Accessories[i].Id);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(-1.8f + i * 0.4f, 0.45f + (i % 2) * 0.12f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = MetaCatalog.Icon(MetaCatalog.Accessories[i].Icon);
            go.transform.localScale = Vector3.one * 0.55f;
            go.AddComponent<FloatBob>().height = 0.05f;
            go.AddComponent<Billboard>();
            _charms[i] = sr;
        }
        _wornLight = new GameObject("Worn Light").AddComponent<Light>();
        _wornLight.transform.SetParent(transform, false);
        _wornLight.type = LightType.Point;
        _wornLight.range = 2.5f;
        _wornLight.intensity = 3f;
        _wornLight.shadows = LightShadows.None;
        Refresh();
    }

    private void Refresh()
    {
        MetaCatalog.Accessory worn = MetaCatalog.Worn;
        _wornLight.enabled = false;
        for (int i = 0; i < _charms.Length; i++)
        {
            MetaCatalog.Accessory a = MetaCatalog.Accessories[i];
            bool owned = MetaProgress.Owns(a.Id);
            _charms[i].color = owned ? Color.white : new Color(0.15f, 0.08f, 0.12f, 0.9f);
            _charms[i].transform.localScale = Vector3.one * (a == worn ? 0.75f : 0.55f);
            if (a == worn)
            {
                _wornLight.enabled = true;
                _wornLight.color = a.Tint;
                _wornLight.transform.position = _charms[i].transform.position + Vector3.back * 0.3f;
            }
        }
    }
}
