using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Import settings for the hub's pixel art (Resources/Meta, drawn in Aseprite; sources in Art/Meta): point-filtered,
/// uncompressed, the two sheets cut into named sprites, nine-slice borders on the frames and buttons.
/// Tools > Lobby > Import Meta Art (also run by the lobby builder).
/// </summary>
public static class MetaArtImport
{
    private const string Dir = "Assets/Resources/Meta/";

    private static readonly string[][] IconGrid =
    {
        new[] { "ink", "page_vitality", "page_ferocity", "page_endurance", "page_wellspring", "page_satchel", "page_inkwell", "page_fortune" },
        new[] { "page_epilogue", "acc_quill", "acc_seal", "acc_locket", "acc_sigil_fire", "acc_sigil_ice", "acc_sigil_lightning", "acc_sigil_wind" },
        new[] { "acc_sigil_earth", "acc_die", "acc_bookmark", "obol", "acc_purse" },
    };

    // The in-run screens (the shrine, the peddler): obsidian frame with skull corners, stone altar cards.
    private static readonly (string name, int x, int y, int w, int h, int border)[] HellPieces =
    {
        ("hell_frame", 0, 0, 64, 64, 20), ("altar", 64, 0, 40, 56, 10), ("altar_lit", 104, 0, 40, 56, 10),
    };

    // name, x, y (from the top), w, h, nine-slice border
    private static readonly (string name, int x, int y, int w, int h, int border)[] UiPieces =
    {
        ("slot", 0, 0, 24, 24, 6), ("slot_selected", 24, 0, 24, 24, 6),
        ("btn_seal", 48, 0, 48, 16, 5), ("btn_paper", 48, 16, 48, 16, 5), ("btn_close", 96, 0, 14, 14, 0),
        ("pip_full", 112, 0, 8, 8, 0), ("pip_empty", 112, 8, 8, 8, 0),
        ("ui_ink_plate", 0, 24, 40, 14, 4), ("ui_banner", 40, 32, 64, 18, 6),
        ("xp_frame", 0, 40, 40, 6, 2), ("xp_fill", 0, 48, 38, 4, 1),
        ("worn_glow", 104, 32, 24, 24, 0), ("gate_card", 0, 56, 64, 40, 10),
        // the buttons' other states (MetaUi.Button swaps to them)
        ("btn_seal_hover", 0, 96, 48, 16, 5), ("btn_paper_hover", 48, 96, 48, 16, 5),
        ("btn_seal_pressed", 0, 112, 48, 16, 5), ("btn_paper_pressed", 48, 112, 48, 16, 5),
        ("btn_seal_disabled", 0, 128, 48, 16, 5), ("btn_paper_disabled", 48, 128, 48, 16, 5),
    };

    // The pause menu: the red slash behind the chosen line, the torn black slab under each, the bone title strip, the
    // halftone that tints the frozen game, the cursor flame. (pause_knight, the cut-in, is a single sprite.)
    private static readonly (string name, int x, int y, int w, int h, int border)[] PausePieces =
    {
        ("pause_slash", 0, 0, 96, 24, 10), ("pause_slab", 0, 24, 64, 16, 5), ("pause_plate", 64, 24, 64, 24, 6),
        ("pause_halftone", 128, 24, 8, 8, 0), ("pause_flame", 136, 24, 12, 16, 0),
    };

    [MenuItem("Tools/Lobby/Import Meta Art")]
    public static void Run()
    {
        Sheet("meta_icons", 72, IconGrid.SelectMany((row, r) => row.Select((n, c) => (n, c * 24, r * 24, 24, 24, 0))).ToArray(), 100);
        Sheet("meta_ui", 144, UiPieces, 25);
        Sheet("hell_ui", 64, HellPieces, 25);
        Sheet("pause_ui", 48, PausePieces, 25);
        foreach (string single in new[] { "book_spread", "bindery_board", "summary_page", "codex_cover", "compendium_cover", "book_page", "pause_knight" }) Single(single);
        foreach (var foe in MetaCatalog.Foes) if (AssetImporter.GetAtPath(Dir + "foe_" + foe.Id + ".png") != null) Single("foe_" + foe.Id);
        AssetDatabase.Refresh();
    }

    private static TextureImporter Base(string file, float ppu)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(Dir + file + ".png");
        ti.textureType = TextureImporterType.Sprite;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.spritePixelsPerUnit = ppu;
        ti.wrapMode = TextureWrapMode.Clamp;
        return ti;
    }

    private static void Single(string file)
    {
        TextureImporter ti = Base(file, 100);
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.SaveAndReimport();
    }

    private static void Sheet(string file, int height, (string name, int x, int y, int w, int h, int border)[] pieces, float ppu)
    {
        TextureImporter ti = Base(file, ppu);
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(ti);
        provider.InitSpriteEditorDataProvider();
        var rects = new List<SpriteRect>();
        foreach (var p in pieces)
        {
            rects.Add(new SpriteRect
            {
                name = p.name,
                rect = new Rect(p.x, height - p.y - p.h, p.w, p.h),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = new Vector4(p.border, p.border, p.border, p.border),
                spriteID = GUID.Generate(),
            });
        }
        provider.SetSpriteRects(rects.ToArray());
        var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply();
        ti.SaveAndReimport();
    }
}
