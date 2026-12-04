using UnityEditor;
using UnityEngine;

/// <summary>
/// Один раз переимпортирует спрайты снарядов из Art/FX, если у них ещё старый pivot по центру
/// (новый pivot — в голове снаряда, см. PixelArtImporter.ProjectileHeads).
/// Переимпортирует только эти файлы, а не весь проект.
/// </summary>
static class ProjectilePivotFix
{
    [InitializeOnLoadMethod]
    static void FixOnce()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Train Hell/Обновить pivot снарядов")]
    static void Run()
    {
        int fixedCount = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/FX" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!PixelArtImporter.TryGetProjectileHead(path, out float headX)) continue;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            if (s.spriteAlignment == (int)SpriteAlignment.Custom && Mathf.Approximately(s.spritePivot.x, headX)) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            fixedCount++;
        }
        if (fixedCount > 0) Debug.Log($"[Train Hell] Pivot снарядов обновлён: {fixedCount} спрайтов.");
    }
}
