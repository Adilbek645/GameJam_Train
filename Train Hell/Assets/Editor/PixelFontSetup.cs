using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Пиксельный шрифт: импорт без сглаживания (Hinted Raster) и замена шрифта во всех готовых сценах и префабах
/// (главное меню, окна настроек и управления, пауза): шрифт, размер по сетке 8/16/24, пиксельная обводка.
/// Запускается сам, пока где-то остался старый шрифт; вручную — Train Hell → Пиксельный шрифт → Применить везде.
/// </summary>
class PixelFontSetup : AssetPostprocessor
{
    const string FontPath = "Assets/Resources/Fonts/TrainHellPixel.ttf";
    const string BuiltinFontGuid = "guid: 0000000000000000e000000000000000";
    static readonly string[] PrefabFolders = { "Assets/Prefabs", "Assets/Resources" };
    const string ScenesFolder = "Assets/Scenes";

    // ---------- импорт ----------
    void OnPreprocessAsset()
    {
        if (assetPath == FontPath && assetImporter is TrueTypeFontImporter ti) Configure(ti);
    }

    static bool Configure(TrueTypeFontImporter ti)
    {
        bool changed = ti.fontRenderingMode != FontRenderingMode.HintedRaster || ti.fontTextureCase != FontTextureCase.Dynamic
                       || !ti.includeFontData || ti.fontSize != PixelFont.Size;
        ti.fontTextureCase = FontTextureCase.Dynamic;
        ti.fontRenderingMode = FontRenderingMode.HintedRaster; // без сглаживания — чёткие пиксели
        ti.includeFontData = true;
        ti.fontSize = PixelFont.Size;
        return changed;
    }

    // ---------- автозапуск ----------
    [InitializeOnLoadMethod]
    static void Auto()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetImporter.GetAtPath(FontPath) is TrueTypeFontImporter ti && Configure(ti)) ti.SaveAndReimport();
            if (Targets().Any()) Apply(false);
        };
    }

    [MenuItem("Train Hell/Пиксельный шрифт/Применить ко всем сценам и префабам", priority = 140)]
    static void ApplyMenu() => Apply(true);

    /// <summary>Префабы и сцены, где ещё стоит встроенный шрифт (Arial).</summary>
    static System.Collections.Generic.IEnumerable<string> Targets()
    {
        var prefabs = AssetDatabase.FindAssets("t:Prefab", PrefabFolders.Where(AssetDatabase.IsValidFolder).ToArray()).Select(AssetDatabase.GUIDToAssetPath);
        var scenes = AssetDatabase.IsValidFolder(ScenesFolder)
            ? AssetDatabase.FindAssets("t:Scene", new[] { ScenesFolder }).Select(AssetDatabase.GUIDToAssetPath)
            : Enumerable.Empty<string>();
        return prefabs.Concat(scenes).Where(p => File.Exists(p) && UsesBuiltinFont(File.ReadAllText(p)));
    }

    static bool UsesBuiltinFont(string yaml) => yaml.Contains("m_Font: {fileID: 10102, " + BuiltinFontGuid);

    static void Apply(bool log)
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            if (log) Debug.LogWarning("[Train Hell] Нет шрифта: python Tools/UI/make_pixel_font.py " + FontPath);
            return;
        }
        int count = 0;
        // Сначала вложенные префабы (окна), потом те, что их содержат (пауза), потом сцены
        var targets = Targets().OrderBy(p => p.EndsWith(".unity") ? 2 : p.StartsWith("Assets/Resources") ? 1 : 0).ToList();
        foreach (var path in targets)
        {
            if (path.EndsWith(".prefab"))
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                if (Fix(root, font)) { PrefabUtility.SaveAsPrefabAsset(root, path); count++; }
                PrefabUtility.UnloadPrefabContents(root);
                continue;
            }
            var scene = SceneManager.GetSceneByPath(path);
            if (scene.isLoaded)
            {
                // Открытую сцену не сохраняем сами — в ней могут быть твои несохранённые правки
                if (scene.GetRootGameObjects().Aggregate(false, (c, g) => Fix(g, font) | c))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    Debug.Log($"[Train Hell] Пиксельный шрифт применён в открытой сцене {scene.name} — сохрани её (Ctrl+S).");
                    count++;
                }
                continue;
            }
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            if (scene.GetRootGameObjects().Aggregate(false, (c, g) => Fix(g, font) | c))
            {
                EditorSceneManager.SaveScene(scene);
                count++;
            }
            EditorSceneManager.CloseScene(scene, true);
        }
        AssetDatabase.SaveAssets();
        if (count > 0 || log) Debug.Log($"[Train Hell] Пиксельный шрифт: обновлено сцен и префабов — {count}.");
    }

    /// <summary>Шрифт, размер по сетке, пиксельная обводка вместо обычной. Объекты вложенных префабов — не трогаем (у них свой ассет).</summary>
    static bool Fix(GameObject root, Font font)
    {
        bool changed = false;
        foreach (var t in root.GetComponentsInChildren<Text>(true))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) continue;
            if (t.font != font) { t.font = font; changed = true; }
            int size = PixelFont.Snap(t.fontSize);
            if (size != t.fontSize) { t.fontSize = size; changed = true; }

            var outline = t.GetComponent<Outline>();
            if (outline != null)
            {
                var color = outline.effectColor;
                Object.DestroyImmediate(outline, true);
                t.gameObject.AddComponent<PixelOutline>().effectColor = color;
                changed = true;
            }
            else if (t.GetComponent<PixelOutline>() == null)
            {
                t.gameObject.AddComponent<PixelOutline>().effectColor = UIKit.Outline;
                changed = true;
            }

            // Тень (заголовок меню) — на целый пиксель шрифта вниз
            var shadow = t.GetComponents<Shadow>().FirstOrDefault(s => s.GetType() == typeof(Shadow));
            if (shadow != null)
            {
                var d = new Vector2(0f, -Mathf.Max(1, size / PixelFont.Size));
                if (shadow.effectDistance != d) { shadow.effectDistance = d; changed = true; }
            }
        }
        return changed;
    }
}
