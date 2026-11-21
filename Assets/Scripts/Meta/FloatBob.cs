using UnityEngine;

/// <summary>Floats and turns a prop: the hovering Scribe, books drifting round the Library, the Binder's wares.</summary>
public class FloatBob : MonoBehaviour
{
    public float height = 0.15f;
    public float speed = 1f;
    public float spin;          // degrees per second about Y
    public float flap;          // a book's covers: degrees of rock about Z
    private Vector3 _base;
    private float _phase;

    private void Start()
    {
        _base = transform.localPosition;
        _phase = Random.value * 10f;
    }

    private void Update()
    {
        float t = Time.time * speed + _phase;
        transform.localPosition = _base + Vector3.up * Mathf.Sin(t) * height;
        if (spin != 0f) transform.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
        if (flap != 0f)
        {
            Vector3 e = transform.localEulerAngles;
            e.z = Mathf.Sin(t * 2.3f) * flap;
            transform.localEulerAngles = e;
        }
    }
}
