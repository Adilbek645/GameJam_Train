using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Хитбоксы по реальным пикселям спрайтов, а не «на глаз»:
///   • враги — круг по непрозрачной части кадра ходьбы (центр и радиус);
///   • пули врагов — чуть меньше видимой пули (честно для игрока);
///   • заклинания — по высоте видимого снаряда (щедро для игрока);
///   • маг — маленький хитбокс в центре тела (bullet hell), коллизия движения — у ног;
///   • предметы — коробка по непрозрачной ширине, высотой с «основание» (за верх можно зайти).
/// Меню: Train Hell → Пересчитать хитбоксы. Вызывается и при сборке вагонов.
/// </summary>
public static class HitboxBaker
{
    const float Ppu = PixelArtImporter.PixelsPerUnit;

    /// <summary>Непрозрачная часть спрайта в пикселях текстуры (y снизу). null — спрайт пустой или не найден.</summary>
    public static RectInt? OpaqueRect(Sprite sprite)
    {
        if (sprite == null) return null;
        string path = AssetDatabase.GetAssetPath(sprite);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var tex = new Texture2D(2, 2);
        if (!tex.LoadImage(File.ReadAllBytes(path))) { Object.DestroyImmediate(tex); return null; }
        var px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[y * w + x].a < 128) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        Object.DestroyImmediate(tex);
        if (maxX < 0) return null;
        return new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    [MenuItem("Train Hell/Пересчитать хитбоксы")]
    public static void BakeAllMenu()
    {
        BakeAssets();
        foreach (var path in TrainRoute.Scenes.Select(s => $"Assets/Scenes/{s}.unity").Where(File.Exists))
            ApplyToScene(path, BakeScene);
        Debug.Log("[Train Hell] Хитбоксы пересчитаны по спрайтам.");
    }

    /// <summary>Враги, атаки, заклинания.</summary>
    public static void BakeAssets()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:EnemyDefinition"))
        {
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (d == null) continue;
            var body = d.walkFrames != null && d.walkFrames.Length > 0 ? OpaqueRect(d.walkFrames[0]) : null;
            if (body.HasValue)
            {
                var r = body.Value;
                d.bodyCenterHeight = (r.y + r.height * 0.5f) / Ppu;
                // Круг чуть меньше средней стороны: касается видимого тела, а не пустых углов
                d.bodyRadius = Mathf.Clamp((r.width + r.height) * 0.5f * 0.4f / Ppu, 0.18f, 0.6f);
            }
            var bullet = OpaqueRect(d.bulletSprite);
            if (bullet.HasValue)
                d.bulletRadius = Mathf.Max(0.06f, Mathf.Min(bullet.Value.width, bullet.Value.height) * 0.4f / Ppu);
            EditorUtility.SetDirty(d);
        }

        foreach (var guid in AssetDatabase.FindAssets("t:SpellDefinition"))
        {
            var s = AssetDatabase.LoadAssetAtPath<SpellDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (s == null || s.loopFrames == null || s.loopFrames.Length == 0) continue;
            var r = OpaqueRect(s.loopFrames[0]);
            // Снаряд летит вправо: попадает всё, что задевает его видимую высоту
            if (r.HasValue) s.hitRadius = Mathf.Clamp(r.Value.height * 0.5f / Ppu, 0.12f, 0.5f);
            EditorUtility.SetDirty(s);
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>Маг и предметы в сцене. true — что-то поменялось.</summary>
    public static bool BakeScene(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Player") BakePlayer(root);
            if (root.name == "Props")
                foreach (Transform prop in root.transform) BakeProp(prop.gameObject);
        }
        return true;
    }

    public static void BakePlayer(GameObject player)
    {
        var sr = player.GetComponentInChildren<SpriteRenderer>();
        var r = sr != null ? OpaqueRect(sr.sprite) : null;
        if (!r.HasValue) return;
        var rect = r.Value;
        float centerY = (rect.y + rect.height * 0.5f) / Ppu;

        var hp = player.GetComponent<PlayerHealth>();
        if (hp != null)
        {
            hp.hitCenterOffset = new Vector2(0f, centerY);
            // Маленький, но не точечный: ~треть ширины тела
            hp.hitRadius = Mathf.Clamp(rect.width * 0.3f / Ppu, 0.15f, 0.25f);
            EditorUtility.SetDirty(hp);
        }
        var col = player.GetComponent<CircleCollider2D>();
        if (col != null)
        {
            // Коллизия движения — у ног: можно заходить «за» предметы и прижиматься к стенам
            col.radius = Mathf.Clamp(rect.width * 0.4f / Ppu, 0.2f, 0.35f);
            col.offset = new Vector2(0f, rect.y / Ppu + col.radius);
            EditorUtility.SetDirty(col);
        }
    }

    public static void BakeProp(GameObject prop)
    {
        var box = prop.GetComponent<BoxCollider2D>();
        var sr = prop.GetComponent<SpriteRenderer>();
        if (box == null || sr == null) return;
        var r = OpaqueRect(sr.sprite);
        if (!r.HasValue) return;
        var rect = r.Value;
        float texW = sr.sprite.rect.width;
        float width = rect.width / Ppu;
        float height = Mathf.Min(rect.height / Ppu, Mathf.Max(0.5f, rect.height * 0.6f / Ppu));
        // pivot у предметов — снизу по центру
        float centerX = (rect.x + rect.width * 0.5f - texW * 0.5f) / Ppu;
        box.size = new Vector2(width, height);
        box.offset = new Vector2(centerX, rect.y / Ppu + height * 0.5f);
        EditorUtility.SetDirty(box);
    }

    static void ApplyToScene(string path, System.Func<Scene, bool> apply)
    {
        var active = SceneManager.GetActiveScene();
        if (active.path == path)
        {
            if (apply(active)) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(active);
            return;
        }
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
        if (apply(scene)) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    }
}
