using UnityEditor;
using UnityEngine;

/// <summary>
/// Автоматически настраивает импорт пиксель-арта: Sprite, 16 PPU, Point, без сжатия.
/// Тайлы — pivot по центру, персонажи и предметы — pivot снизу по центру (для сортировки по Y).
/// </summary>
public class PixelArtImporter : AssetPostprocessor
{
    public const int PixelsPerUnit = 16;

    // Pivot по центру: тайлы, пули, иконки интерфейса, эффекты магии
    static readonly string[] TileFolders = { "Assets/Art/Tilesets/Tiles/", "Assets/Art/Bullets/", "Assets/Art/UI/", "Assets/Art/FX/", "Assets/Art/Env/" };
    static readonly string[] SpriteFolders = { "Assets/Art/Props/", "Assets/Chaarcters/Player/Sprites/", "Assets/Chaarcters/Enemies/Sprites/", "Assets/Art/Env/Props/" };
    // Только нужные паки эффектов (весь Gigapack не трогаем — он огромный)
    public static readonly string[] VfxFolders = { "Assets/Effects/Holy VFX 01/Separated Frames/" };

    void OnPreprocessTexture()
    {
        bool isTile = StartsWithAny(assetPath, TileFolders);
        bool isSprite = StartsWithAny(assetPath, SpriteFolders);
        bool isVfx = StartsWithAny(assetPath, VfxFolders);
        if (!isTile && !isSprite && !isVfx) return;

        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = PixelsPerUnit;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        // Фоны параллакса экрана выбора вагона (bg_*) прокручиваются — им нужен повтор
        bool repeat = System.IO.Path.GetFileName(assetPath).StartsWith("bg_");
        ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        // Предметы (снизу по центру) важнее общей папки: Art/Env/Props лежит внутри Art/Env
        s.spriteAlignment = (int)(isSprite ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
        if (isVfx)
        {
            // Снаряды нарисованы летящими вправо: pivot ставим в яркое ядро, чтобы вращение и коллизия были в нём
            bool projectile = assetPath.Contains("Repeatable") || assetPath.Contains("Initial");
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = projectile ? new Vector2(19f / 32f, 0.5f) : new Vector2(0.5f, 0.5f);
        }
        if (TryGetProjectileHead(assetPath, out float headX))
        {
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = new Vector2(headX, 0.5f);
        }
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteGenerateFallbackPhysicsShape = true;
        ti.SetTextureSettings(s);
    }

    /// <summary>
    /// Снаряды заклинаний из Art/FX нарисованы летящими вправо и занимают почти весь кадр 16 px.
    /// Pivot ставим в «голову» снаряда: попадание считается по острию, а хвост тянется назад.
    /// (доля ширины кадра, 0 — левый край, 1 — правый)
    /// </summary>
    public static readonly (string prefix, float headX)[] ProjectileHeads =
    {
        ("Assets/Art/FX/fireball_", 11f / 16f),
        ("Assets/Art/FX/ice_shard_", 13f / 16f),
        ("Assets/Art/FX/lightning_", 13f / 16f),
        ("Assets/Art/FX/wind_wave_", 11f / 16f),
    };

    public static bool TryGetProjectileHead(string path, out float headX)
    {
        foreach (var (prefix, x) in ProjectileHeads)
            if (path.StartsWith(prefix)) { headX = x; return true; }
        headX = 0.5f;
        return false;
    }

    static bool StartsWithAny(string path, string[] prefixes)
    {
        foreach (var p in prefixes)
            if (path.StartsWith(p)) return true;
        return false;
    }
}
