using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Over an enemy's head, what's built up on it of the player's two elements (<see cref="ElementMark"/>): one row of pips, one
/// for every hit it takes, the left hand's filling it from the left and the right's from the right, so it's plain what's
/// left and whose. Full, it pulses, with the Twin Strike's sign over it where it's waiting for one; the reaction bursts it. A bare Swift gauntlet's jabs (a catalyst) get a row of their own. Drawn over everything,
/// and kept on the screen when the head it belongs over is above the top of it.
/// </summary>
[DefaultExecutionOrder(300)] // after the camera's moved
public class ReactionMeter : MonoBehaviour
{
    private const float PipStep = 0.23f, IconGap = 0.34f, RowStep = 0.36f;
    private static readonly Color PlateColour = new Color(0.07f, 0.03f, 0.05f, 0.78f);
    private static readonly Color Violet = new Color(0.8f, 0.55f, 1f);

    private class Row
    {
        public Transform Root;
        public SpriteRenderer Plate, Icon, Icon2;
        public readonly List<SpriteRenderer> Pips = new List<SpriteRenderer>();
        public readonly List<int> Shown = new List<int>();
        public readonly List<float> Pop = new List<float>();
        public ElementType Element;
        public bool Full;
        public float Hits, Hits2;
        public ElementType Element2;
    }

    private BaseEnemy _enemy;
    private ElementMark _mark;
    private float _top;
    private readonly Row[] _rows = new Row[2]; // the two elements', and the catalyst
    private SpriteRenderer _twin;              // both hands together
    private static readonly Color TwinGold = new Color(0.72f, 0.52f, 0.16f);
    private float _shown;       // 0 hidden, 1 out
    private float _burst = -1f; // seconds since the last reaction
    private int _reactions;

    public static void Show(BaseEnemy enemy, ElementMark mark)
    {
        var meter = new GameObject("ReactionMeter").AddComponent<ReactionMeter>();
        meter._enemy = enemy;
        meter._mark = mark;
        meter._top = TopOf(enemy);
        for (int i = 0; i < 2; i++) meter._rows[i] = meter.NewRow();
        meter._twin = NewSprite(meter.transform, "Twin", 302);
        meter._twin.sprite = ElementSigns.Twin;
        meter._twin.color = TwinGold;
        meter._twin.gameObject.SetActive(false);
        meter.LateUpdate();
    }

    /// <summary>How tall an enemy is, from its feet.</summary>
    public static float TopOf(BaseEnemy enemy)
    {
        float top = 0f;
        foreach (SkinnedMeshRenderer part in enemy.GetComponentsInChildren<SkinnedMeshRenderer>())
            top = Mathf.Max(top, part.bounds.max.y - enemy.transform.position.y);
        return Mathf.Min(top, 8f);
    }

    /// <summary>Where an enemy's status icons go, and how much bigger to draw them so they're much the same size on the screen
    /// near or far: over its head and its health bar, or under the top of the screen where the head's above that. Its
    /// counter goes on top of them.</summary>
    public static Vector3 Over(BaseEnemy enemy, float top, out float scale)
    {
        Vector3 feet = enemy.transform.position;
        Vector3 at = feet + Vector3.up * Mathf.Max(2.75f, top + 0.3f);
        scale = UiSize.Scale(UiSize.Kind.Status);
        Camera view = Camera.main;
        if (view == null) return at;
        Vector3 seen = view.WorldToViewportPoint(at);
        if (seen.z <= 0.5f) return at;
        scale = Mathf.Clamp(seen.z / 5.2f, 0.7f, 3.4f) * UiSize.Scale(UiSize.Kind.Status);

        // Over the top of the enemy as it's seen. Looking down on it, "above its head" points back at the camera and lands
        // on its face, so it goes over the highest corner of the box it stands in, on the screen.
        float reach = enemy.TryGetComponent(out Collider body) ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) : 0.5f;
        float highest = seen.y;
        for (int corner = 0; corner < 4; corner++)
        {
            Vector3 c = feet + new Vector3(corner % 2 == 0 ? -reach : reach, top, corner < 2 ? -reach : reach);
            Vector3 v = view.WorldToViewportPoint(c);
            if (v.z > 0.5f) highest = Mathf.Max(highest, v.y);
        }
        if (highest > seen.y)
        {
            seen.y = highest;
            at = view.ViewportToWorldPoint(seen);
        }
        at += view.transform.up * (Mathf.Max(0f, scale * IconScale - 1f) * 0.45f); // clear of the health bar, which doesn't grow
        seen = view.WorldToViewportPoint(at);
        if (seen.y <= 0.77f) return at;
        seen.y = 0.77f;
        return view.ViewportToWorldPoint(seen);
    }

    /// <summary>The icons', of that.</summary>
    public const float IconScale = 0.75f;

    private static Material _overlay;
    /// <summary>For sprites drawn over everything in the world.</summary>
    public static Material Overlay => _overlay != null ? _overlay : _overlay = new Material(HellFx.Load("OverlaySprite"));

    private Row NewRow()
    {
        var row = new Row { Root = new GameObject("Row").transform };
        row.Root.SetParent(transform, false);
        row.Plate = NewSprite(row.Root, "Plate", 299);
        row.Plate.sprite = ElementSigns.Plate;
        row.Plate.drawMode = SpriteDrawMode.Sliced;
        row.Plate.color = PlateColour;
        row.Icon = NewSprite(row.Root, "Sign", 300);
        row.Icon2 = NewSprite(row.Root, "Sign 2", 300);
        row.Root.gameObject.SetActive(false);
        return row;
    }

    private static SpriteRenderer NewSprite(Transform parent, string name, int order)
    {
        var sprite = new GameObject(name).AddComponent<SpriteRenderer>();
        sprite.transform.SetParent(parent, false);
        sprite.sharedMaterial = Overlay;
        sprite.sortingOrder = order;
        return sprite;
    }

    private void LateUpdate()
    {
        if (_enemy == null || _mark == null) { Destroy(gameObject); return; }

        if (_mark.Reactions != _reactions)
        {
            _reactions = _mark.Reactions;
            _burst = 0f;
            if (_rows[0].Element != ElementType.Physical) // all there, for the moment it goes
                Share(_rows[0], _rows[0].Element, _rows[0].Element2, _mark.Rule.Total - _mark.Rule.Each, _mark.Rule.Each, 0);
        }
        bool bursting = _burst >= 0f && _burst < 0.3f;
        if (_burst >= 0f) _burst += Time.unscaledDeltaTime;

        bool any = !_enemy.IsDead() && (_mark.Meters.Count > 0 || _mark.Catalyst > 0);
        _shown = Mathf.MoveTowards(_shown, any || bursting ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
        if (_shown <= 0f)
        {
            if (_enemy.IsDead()) Destroy(gameObject);
            foreach (Row row in _rows) row.Root.gameObject.SetActive(false);
            _twin.gameObject.SetActive(false);
            return;
        }

        Place();
        if (!bursting) // the rows as they were, while they burst
        {
            int used = 0;
            if (_mark.Meters.Count == 2)
            {
                ElementMark.Meter left = _mark.Meters[0].Right ? _mark.Meters[1] : _mark.Meters[0];
                ElementMark.Meter right = left == _mark.Meters[0] ? _mark.Meters[1] : _mark.Meters[0];
                Share(_rows[0], left.Element, right.Element, left.Hits, right.Hits, used++);
            }
            else if (any) _rows[0].Root.gameObject.SetActive(false);
            if (_mark.Catalyst > 0) Fill(_rows[1], ElementType.Physical, _mark.Catalyst, ElementReactions.MaxCatalyst, Violet, used);
            else _rows[1].Root.gameObject.SetActive(false);

            bool waiting = any && _mark.Primed && !_mark.Rule.Auto;
            _twin.gameObject.SetActive(waiting);
            if (waiting)
            {
                _twin.transform.localPosition = new Vector3(0f, RowStep * (_mark.Catalyst > 0 ? 2f : 1f) + 0.04f, 0f);
                _twin.transform.localScale = Vector3.one * (1.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 12f));
            }        }

        float out_ = bursting ? _burst / 0.3f : 0f;
        foreach (Row row in _rows) if (row.Root.gameObject.activeSelf) Animate(row, out_);
    }

    private void Place()
    {
        Camera view = Camera.main;
        Vector3 at = Over(_enemy, _top, out float scale);
        if (view == null) { transform.position = at; return; }
        transform.position = at + view.transform.up * (0.56f * scale);
        transform.rotation = view.transform.rotation;
        transform.localScale = Vector3.one * (scale * Mathf.SmoothStep(0f, 1f, _shown));
    }

    // One row for the two elements: the left hand's fills it from the left, the right's from the right.
    private void Share(Row row, ElementType left, ElementType right, float hits, float hits2, int line)
    {
        ElementReactions.Rule rule = _mark.Rule;
        Fill(row, left, 0f, rule.Total, PlayerBow.Colour(left), line);
        row.Element2 = right;
        row.Full = hits + hits2 > rule.Total - 0.01f && hits > rule.Each - 0.01f && hits2 > rule.Each - 0.01f;

        float gap = rule.Most == rule.Each ? 0.1f : 0f; // each hand's half its own
        float wide = IconGap * 2f + (rule.Total - 1) * PipStep + gap;
        row.Plate.size = new Vector2(wide + 0.42f, RowStep - 0.02f);
        Color litLeft = Lit(PlayerBow.Colour(left)), litRight = Lit(PlayerBow.Colour(right));
        row.Icon.transform.localPosition = new Vector3(-wide * 0.5f, 0f, 0f);
        row.Icon.color = hits > 0f ? litLeft : Dim(litLeft);
        row.Icon2.gameObject.SetActive(true);
        row.Icon2.sprite = ElementSigns.Icon(right);
        row.Icon2.transform.localPosition = new Vector3(wide * 0.5f, 0f, 0f);
        row.Icon2.color = hits2 > 0f ? litRight : Dim(litRight);
        for (int i = 0; i < rule.Total; i++)
        {
            int fromLeft = FillOf(hits, i), fromRight = FillOf(hits2, rule.Total - 1 - i);
            bool rights = fromRight > fromLeft;
            int fill = Mathf.Max(fromLeft, fromRight);
            SpriteRenderer pip = row.Pips[i];
            if (fill > row.Shown[i]) row.Pop[i] = 1f;
            row.Shown[i] = fill;
            pip.sprite = ElementSigns.Pip(fill);
            pip.flipX = rights;
            pip.color = fill == 0 ? Color.white : rights ? litRight : litLeft;
            pip.transform.localPosition = new Vector3(-wide * 0.5f + IconGap + i * PipStep + (i >= rule.Total / 2 ? gap : 0f), 0f, 0f);
        }
    }

    private static int FillOf(float hits, int pip) => hits >= pip + 0.99f ? 2 : hits >= pip + 0.4f ? 1 : 0;

    // Deep and dim, or the bloom washes them all out to white.
    private static Color Lit(Color colour)
    {
        Color.RGBToHSV(colour, out float hue, out float depth, out _);
        return Color.HSVToRGB(hue, Mathf.Min(1f, depth * 1.35f), 0.62f);
    }

    private static Color Dim(Color lit) => new Color(lit.r * 0.5f, lit.g * 0.5f, lit.b * 0.5f, 1f);

    // Line 0's the lowest: they stack up, away from what's under them.
    private void Fill(Row row, ElementType element, float hits, int needed, Color colour, int line)
    {
        row.Root.gameObject.SetActive(true);
        row.Root.localPosition = new Vector3(0f, line * RowStep, 0f);
        row.Element = element;
        row.Full = hits >= needed;
        row.Icon.sprite = ElementSigns.Icon(element);
        Color lit = Lit(colour);
        row.Icon.color = hits > 0f ? lit : Dim(lit);
        row.Icon2.gameObject.SetActive(false);

        while (row.Pips.Count < needed)
        {
            row.Pips.Add(NewSprite(row.Root, "Pip", 301));
            row.Shown.Add(0);
            row.Pop.Add(0f);
        }
        float wide = IconGap + (needed - 1) * PipStep;
        row.Plate.size = new Vector2(wide + 0.42f, RowStep - 0.02f);
        row.Icon.transform.localPosition = new Vector3(-wide * 0.5f, 0f, 0f);
        for (int i = 0; i < row.Pips.Count; i++)
        {
            SpriteRenderer pip = row.Pips[i];
            pip.gameObject.SetActive(i < needed);
            if (i >= needed) continue;
            int fill = FillOf(hits, i);
            pip.flipX = false;
            if (element == ElementType.Physical) // Share does its own
            {
                if (fill > row.Shown[i]) row.Pop[i] = 1f;
                row.Shown[i] = fill;
            }
            pip.sprite = ElementSigns.Pip(fill);
            pip.color = fill > 0 ? lit : Color.white;
            pip.transform.localPosition = new Vector3(-wide * 0.5f + IconGap + i * PipStep, 0f, 0f);
        }
    }

    private void Animate(Row row, float burst)
    {
        float pulse = row.Full ? 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 12f) : 1f;
        float grow = 1f + burst * 0.9f, alpha = 1f - burst * burst;
        row.Icon.transform.localScale = Vector3.one * (pulse * grow);
        row.Icon.color = Faded(row.Icon.color, alpha);
        row.Icon2.transform.localScale = row.Icon.transform.localScale;
        row.Icon2.color = Faded(row.Icon2.color, alpha);
        row.Plate.color = Faded(PlateColour, PlateColour.a * alpha);
        for (int i = 0; i < row.Pips.Count; i++)
        {
            row.Pop[i] = Mathf.MoveTowards(row.Pop[i], 0f, Time.unscaledDeltaTime / 0.22f);
            row.Pips[i].transform.localScale = Vector3.one * ((row.Full ? pulse : 1f) * (1f + row.Pop[i] * 0.8f) * grow);
            row.Pips[i].color = Faded(row.Pips[i].color, alpha);
        }
    }

    private static Color Faded(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);
}
