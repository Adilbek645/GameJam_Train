using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Собирает Resources/RunArt.asset: все спрайты из Assets/Art/UI (HUD, иконки, поезд для экрана выбора),
/// текстуры фона bg_* (с повтором для параллакса) и все заклинания из Assets/Spells.
/// Запускается сам после компиляции; вручную — Train Hell → Обновить арт забега.
/// </summary>
static class RunArtSetup
{
    const string AssetPath = "Assets/Resources/RunArt.asset";
    const string UiFolder = "Assets/Art/UI";
    const string EnvFolder = "Assets/Art/Env"; // окружение вагона: колёса, насыпь, вид из окон, лужи, бочка с маслом
    const string SpellsFolder = "Assets/Spells";
    const string SpriteMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    [InitializeOnLoadMethod]
    static void Auto()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () => Build(false);
    }

    [MenuItem("Train Hell/Обновить арт забега")]
    static void BuildMenu() => Build(true);

    static void Build(bool log)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder(UiFolder)) return;

        FixBackgroundWrap();
        FixEnvImport();

        var folders = AssetDatabase.IsValidFolder(EnvFolder) ? new[] { UiFolder, EnvFolder } : new[] { UiFolder };
        var sprites = AssetDatabase.FindAssets("t:Sprite", folders)
            .Select(g => AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(s => s != null).Distinct().OrderBy(s => s.name).ToList();
        var textures = AssetDatabase.FindAssets("bg_ t:Texture2D", new[] { UiFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).Distinct().OrderBy(t => t.name).ToList();
        var spells = AssetDatabase.IsValidFolder(SpellsFolder)
            ? AssetDatabase.FindAssets("t:SpellDefinition", new[] { SpellsFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<SpellDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null).OrderBy(s => SpellOrder(s.name)).ToList()
            : new List<SpellDefinition>();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);

        var art = AssetDatabase.LoadAssetAtPath<RunArt>(AssetPath);
        bool created = false;
        if (art == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            art = ScriptableObject.CreateInstance<RunArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
            created = true;
        }

        bool changed = created
            || !art.sprites.SequenceEqual(sprites)
            || !art.textures.SequenceEqual(textures)
            || !art.spells.SequenceEqual(spells)
            || art.spriteMaterial != mat;
        if (!changed) return;

        art.sprites = sprites;
        art.textures = textures;
        art.spells = spells;
        art.spriteMaterial = mat;
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
        if (log || created)
            Debug.Log($"[Train Hell] RunArt: {sprites.Count} спрайтов, {textures.Count} фонов, {spells.Count} заклинаний.");
    }

    // Порядок заклинаний на стартовом экране
    static int SpellOrder(string name)
    {
        string[] order = { "HolyBullet", "Fireball", "IceShard", "Lightning", "WindGust" };
        int i = System.Array.IndexOf(order, name);
        return i < 0 ? 100 : i;
    }

    /// <summary>
    /// Арт окружения мог импортироваться раньше, чем скомпилировался PixelArtImporter (обычной текстурой):
    /// такие файлы переимпортировать — станут спрайтами 16 PPU с нужным pivot.
    /// </summary>
    static void FixEnvImport()
    {
        if (!AssetDatabase.IsValidFolder(EnvFolder)) return;
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { EnvFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null || (ti.textureType == TextureImporterType.Sprite && Mathf.Approximately(ti.spritePixelsPerUnit, PixelArtImporter.PixelsPerUnit))) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }
    }

    /// <summary>Фоны параллакса должны повторяться (RawImage прокручивает uvRect).</summary>
    static void FixBackgroundWrap()
    {
        foreach (var g in AssetDatabase.FindAssets("bg_ t:Texture2D", new[] { UiFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null || ti.wrapMode == TextureWrapMode.Repeat) continue;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.SaveAndReimport();
        }
    }
}
