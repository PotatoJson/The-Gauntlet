using UnityEngine;

/// <summary>An effect's light, going out over its life.</summary>
public class FxLightFade : MonoBehaviour
{
    public float Seconds = 0.5f;
    private Light _light;
    private float _from, _age;

    private void Awake()
    {
        _light = GetComponent<Light>();
        _from = _light.intensity;
    }

    private void Update()
    {
        _age += Time.deltaTime;
        _light.intensity = _from * Mathf.Clamp01(1f - _age / Seconds);
    }
}
