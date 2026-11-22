using System.Collections.Generic;
using UnityEngine;

/// <summary>The elements' little signs (9 x 9): on the infusion gems, and over an enemy's head as its elements build up.</summary>
public static class ElementSigns
{
    private static readonly Dictionary<ElementType, string[]> Signs = new Dictionary<ElementType, string[]>
    {
        [ElementType.Fire] = new[] { "....#....", "...##....", "...###...", "..####.#.", ".###.###.", ".##..###.", ".##...##.", "..##.##..", "...###..." },
        [ElementType.Ice] = new[] { "....#....", ".#..#..#.", "..#.#.#..", "...###...", "#########", "...###...", "..#.#.#..", ".#..#..#.", "....#...." },
        [ElementType.Lightning] = new[] { ".....##..", "....##...", "...##....", "..##.....", "..#####..", "....##...", "...##....", "..##.....", "..#......" },
        [ElementType.Wind] = new[] { "...###...", ".....##..", "######.#.", "........#", "#########", ".........", "#######..", ".....##..", "...###..." },
        [ElementType.Earth] = new[] { "....#....", "...###...", "..##.##..", ".##...##.", "##.....##", ".##...##.", "..##.##..", "...###...", "....#...." },
        [ElementType.Physical] = new[] { "....#....", "....#....", ".#.###.#.", "..##.##..", "###...###", "..##.##..", ".#.###.#.", "....#....", "....#...." }, // a catalyst's
    };

    // A pip, whole: # is its body, o its rim.
    private static readonly string[] PipRows = { "...oo...", "..o##o..", ".o####o.", "o######o", "o######o", ".o####o.", "..o##o..", "...oo..." };

    private static readonly Dictionary<ElementType, Sprite> Icons = new Dictionary<ElementType, Sprite>();
    private static readonly Sprite[] Pips = new Sprite[3];
    private static Sprite _plate;

    public const float PixelsPerUnit = 36f;

    public static string[] Rows(ElementType element) => Signs[element];

    /// <summary>White, rimmed black, to be tinted.</summary>
    public static Sprite Icon(ElementType element)
    {
        if (Icons.TryGetValue(element, out Sprite sprite) && sprite != null) return sprite;
        string[] rows = Signs[element];
        bool On(int x, int y) => x >= 0 && y >= 0 && x < 9 && y < 9 && rows[y][x] == '#';
        return Icons[element] = Drawn(11, 11, (x, y) =>
        {
            if (On(x - 1, y - 1)) return Color.white;
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                    if (On(x - 1 + ox, y - 1 + oy)) return Color.black;
            return Color.clear;
        });
    }

    /// <summary>One hit's worth: 0 empty, 1 half, 2 full.</summary>
    public static Sprite Pip(int fill)
    {
        if (Pips[fill] != null) return Pips[fill];
        return Pips[fill] = Drawn(8, 8, (x, y) =>
        {
            char c = PipRows[y][x];
            if (c == '.') return Color.clear;
            if (c == 'o') return Color.black;
            bool lit = fill == 2 || (fill == 1 && x < 4);
            return lit ? (x < 4 && y < 4 ? Color.white : new Color(0.82f, 0.82f, 0.82f)) : new Color(0.2f, 0.16f, 0.18f);
        });
    }

    /// <summary>A plain plate with its corners off, to be stretched.</summary>
    public static Sprite Plate => _plate != null ? _plate
        : _plate = Drawn(8, 8, (x, y) => (x == 0 || x == 7) && (y == 0 || y == 7) ? Color.clear : Color.white, 2f);

    // Figures, three pixels by five.
    private static readonly string[] Figures =
    {
        "###|#.#|#.#|#.#|###", ".#.|##.|.#.|.#.|###", "###|..#|###|#..|###", "###|..#|###|..#|###", "#.#|#.#|###|..#|..#",
        "###|#..|###|..#|###", "###|#..|###|#.#|###", "###|..#|..#|.#.|.#.", "###|#.#|###|#.#|###", "###|#.#|###|..#|###",
    };

    private static readonly Dictionary<int, Sprite> Numbers = new Dictionary<int, Sprite>();

    /// <summary>A number, white, rimmed black.</summary>
    public static Sprite Number(int number)
    {
        number = Mathf.Clamp(number, 0, 99);
        if (Numbers.TryGetValue(number, out Sprite sprite) && sprite != null) return sprite;
        string words = number.ToString();
        bool On(int x, int y)
        {
            int at = x / 4;
            if (x < 0 || y < 0 || y > 4 || x % 4 == 3 || at >= words.Length) return false;
            return Figures[words[at] - '0'].Split('|')[y][x % 4] == '#';
        }
        return Numbers[number] = Drawn(words.Length * 4 + 1, 7, (x, y) =>
        {
            if (On(x - 1, y - 1)) return Color.white;
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                    if (On(x - 1 + ox, y - 1 + oy)) return Color.black;
            return Color.clear;
        });
    }

    private static Sprite _twin;
    /// <summary>Two fists coming together, white, rimmed black.</summary>
    public static Sprite Twin
    {
        get
        {
            if (_twin != null) return _twin;
            var rows = new[] { "..............", "..##......##..", ".####.##.####.", "#####.##.#####", "####......####", "#####.##.#####", ".####.##.####.", "..##......##..", ".............." };
            bool On(int x, int y) => x >= 0 && y >= 0 && x < 14 && y < 9 && rows[y][x] == '#';
            return _twin = Drawn(16, 11, (x, y) =>
            {
                if (On(x - 1, y - 1)) return Color.white;
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                        if (On(x - 1 + ox, y - 1 + oy)) return Color.black;
                return Color.clear;
            });
        }
    }

    private static Sprite _blank;
    /// <summary>A blank square, for a shader to draw on.</summary>
    public static Sprite Blank => _blank != null ? _blank : _blank = Drawn(4, 4, (x, y) => Color.white);

    private static Sprite Drawn(int width, int height, System.Func<int, int, Color> at, float border = 0f)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                texture.SetPixel(x, height - 1 - y, at(x, y));
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.one * border);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
