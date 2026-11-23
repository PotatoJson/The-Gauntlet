using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the character screen's rail, gem pouch, swap bar and gem card into the Canvas prefab (Tools > UI > Bake Character
/// Screen), and the gem menu's pouch button and colours into PopUi.prefab, where they used to be built by code each time the
/// game ran. Once baked they can be seen, moved and restyled in
/// the editor; InventoryManager finds them by name and only fills them in. Bake once; run it again only to start over
/// from the code's layout (it replaces what's there).
/// </summary>
public static class CharacterScreenBaker
{
    private const string CanvasPath = "Assets/UI/Canvas.prefab";
    private const string PopPath = "Assets/Gem Upgrades/PopUi.prefab";

    [MenuItem("Tools/UI/Bake Character Screen")]
    public static void Bake()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(CanvasPath);
        try
        {
            InventoryManager screen = root.GetComponentInChildren<InventoryManager>(true);
            if (screen.transform.Find("SwitchGauntlet/Card Primary") != null &&
                !EditorUtility.DisplayDialog("Bake Character Screen", "It's baked already. Replace it with the code's layout?", "Replace", "Cancel"))
                return;
            Unbake(screen.transform);
            screen.BuildScreen();
            PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
            Debug.Log("[CharacterScreenBaker] Baked the character screen into " + CanvasPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        BakePopUi();
    }

    // The gem menu: its third button (the pouch) and the hell colours.
    private static void BakePopUi()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PopPath);
        try
        {
            GemPopupMenu menu = root.GetComponentInChildren<GemPopupMenu>(true);
            var so = new SerializedObject(menu);
            var sub = so.FindProperty("subPanel").objectReferenceValue as GameObject;
            if (sub == null || sub.transform.Find("Pouch") != null) return; // baked already
            menu.BakeLook();
            PrefabUtility.SaveAsPrefabAsset(root, PopPath);
            Debug.Log("[CharacterScreenBaker] Baked the gem menu into " + PopPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // What a bake made, so it can be made again. (The paper note and the two buttons it moved are left where they are.)
    private static void Unbake(Transform screen)
    {
        foreach (string path in new[] { "SwitchGauntlet/Card Primary", "SwitchGauntlet/Card Secondary", "SwitchGauntlet/Pouch",
                     "SwitchGauntlet/Rail Header", "small description/Icon Frame", "small description/Ember Line" })
        {
            Transform t = screen.Find(path);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        Transform bar = screen.Find("SwapOverlay/Swap Bar");
        if (bar == null) return;
        foreach (Transform kept in new[] { bar.Find("ReplaceGauntletBtn"), bar.Find("DiscardBtn") })
            if (kept != null) kept.SetParent(bar.parent, false);
        Object.DestroyImmediate(bar.gameObject);
    }
}
