using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Создаёт заклинание «Святая пуля» (ассет + префаб снаряда из Holy VFX 01)
/// и выдаёт его магу в сцене Wagon_Winter. Ящики и бочки становятся разрушаемыми.
/// Запускается сам один раз; вручную: Train Hell → Настроить святую пулю.
/// </summary>
public static class HolyBulletSetup
{
    const string VfxDir = "Assets/Effects/Holy VFX 01/Separated Frames";
    const string SpellPath = "Assets/Spells/HolyBullet.asset";
    const string PrefabPath = "Assets/Prefabs/Spells/HolyBullet.prefab";
    const string PropsDir = "Assets/Art/Props/winter";
    const string UnlitSpriteMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    [InitializeOnLoadMethod]
    static void AutoSetupOnce()
    {
        if (Application.isBatchMode) return;
        if (SessionState.GetBool("TrainHell.HolyBulletAuto", false)) return;
        SessionState.SetBool("TrainHell.HolyBulletAuto", true);
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(SpellPath) || SceneNeedsSetup()) Setup();
        };
    }

    [MenuItem("Train Hell/Настроить святую пулю")]
    public static void Setup()
    {
        var spell = EnsureSpellAsset();
        if (spell == null) return;

        string scenePath = WagonSceneBuilder.ScenePath;
        if (!File.Exists(scenePath)) return; // сцену соберёт WagonSceneBuilder и сам вызовет SetupScene

        var active = SceneManager.GetActiveScene();
        if (active.path == scenePath)
        {
            if (SetupScene(active, spell))
            {
                EditorSceneManager.MarkSceneDirty(active);
                Debug.Log("[Train Hell] Святая пуля выдана магу. Сохраните сцену (Ctrl+S) и нажмите Play.");
            }
            return;
        }

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        if (SetupScene(scene, spell))
        {
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Train Hell] Святая пуля выдана магу в {scenePath}.");
        }
        EditorSceneManager.CloseScene(scene, true);
    }

    /// <summary>Добавляет магу SpellCaster со святой пулей, предметам — Destructible. true, если что-то поменялось.</summary>
    public static bool SetupScene(Scene scene, SpellDefinition spell)
    {
        bool changed = false;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Player")
            {
                var caster = root.GetComponent<SpellCaster>();
                if (caster == null) { caster = root.AddComponent<SpellCaster>(); changed = true; }
                if (!caster.spells.Contains(spell)) { caster.spells.Add(spell); changed = true; }
                EditorUtility.SetDirty(caster);
            }
            if (root.name == "Props")
            {
                var brokenCrate = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropsDir}/crate_broken.png");
                foreach (Transform prop in root.transform)
                {
                    bool crate = prop.name == "crate";
                    bool barrel = prop.name == "barrel";
                    if (!crate && !barrel) continue;
                    if (prop.GetComponent<Destructible>() != null) continue;
                    var d = prop.gameObject.AddComponent<Destructible>();
                    d.maxHealth = crate ? 30f : 20f;
                    d.brokenSprite = crate ? brokenCrate : null;
                    changed = true;
                }
            }
        }
        return changed;
    }

    public static SpellDefinition EnsureSpellAsset()
    {
        ReimportVfx();
        var spawn = LoadFrames("Initial", 2);
        var loop = LoadFrames("Repeatable", 8);
        var impact = LoadFrames("Impact", 6); // 7-й кадр пустой
        if (loop.Length == 0)
        {
            Debug.LogError($"[Train Hell] Не найдены кадры {VfxDir}/Holy VFX 01 Repeatable*.png");
            return null;
        }

        EnsureFolder(Path.GetDirectoryName(SpellPath).Replace('\\', '/'));
        EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));

        // Префаб снаряда
        var go = new GameObject("HolyBullet");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = loop[0];
        sr.sortingOrder = 10;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMat);
        if (mat != null) sr.sharedMaterial = mat;
        go.AddComponent<Projectile>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);

        // Ассет заклинания (числа не трогаем, если ассет уже есть — их мог настроить гейм-дизайнер)
        var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
        if (spell == null)
        {
            spell = ScriptableObject.CreateInstance<SpellDefinition>();
            spell.displayName = "Святая пуля";
            spell.description = "Выпускает сгусток святого света в сторону курсора.";
            AssetDatabase.CreateAsset(spell, SpellPath);
        }
        spell.projectilePrefab = prefab.GetComponent<Projectile>();
        spell.spawnFrames = spawn;
        spell.loopFrames = loop;
        spell.impactFrames = impact;
        if (spell.icon == null) spell.icon = loop[0];
        EditorUtility.SetDirty(spell);
        AssetDatabase.SaveAssets();
        return spell;
    }

    static bool SceneNeedsSetup()
    {
        string scenePath = WagonSceneBuilder.ScenePath;
        if (!File.Exists(scenePath)) return false;
        // Дёшево проверяем по тексту сцены, есть ли уже ссылка на ассет заклинания
        string guid = AssetDatabase.AssetPathToGUID(SpellPath);
        return string.IsNullOrEmpty(guid) || !File.ReadAllText(scenePath).Contains(guid);
    }

    static Sprite[] LoadFrames(string part, int count)
    {
        return Enumerable.Range(1, count)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"{VfxDir}/Holy VFX 01 {part}{i}.png"))
            .Where(s => s != null)
            .ToArray();
    }

    static void ReimportVfx()
    {
        if (!AssetDatabase.IsValidFolder(VfxDir)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { VfxDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && ti.textureType == TextureImporterType.Sprite && ti.spritePixelsPerUnit == PixelArtImporter.PixelsPerUnit)
                continue; // уже настроено
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
