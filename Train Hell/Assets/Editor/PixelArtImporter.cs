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
    static readonly string[] TileFolders = { "Assets/Art/Tilesets/Tiles/", "Assets/Art/Bullets/", "Assets/Art/UI/", "Assets/Art/FX/" };
    static readonly string[] SpriteFolders = { "Assets/Art/Props/", "Assets/Chaarcters/Player/Sprites/", "Assets/Chaarcters/Enemies/Sprites/" };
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
        ti.wrapMode = TextureWrapMode.Clamp;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteAlignment = (int)(isTile ? SpriteAlignment.Center : SpriteAlignment.BottomCenter);
        if (isVfx)
        {
            // Снаряды нарисованы летящими вправо: pivot ставим в яркое ядро, чтобы вращение и коллизия были в нём
            bool projectile = assetPath.Contains("Repeatable") || assetPath.Contains("Initial");
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = projectile ? new Vector2(19f / 32f, 0.5f) : new Vector2(0.5f, 0.5f);
        }
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteGenerateFallbackPhysicsShape = true;
        ti.SetTextureSettings(s);
    }

    static bool StartsWithAny(string path, string[] prefixes)
    {
        foreach (var p in prefixes)
            if (path.StartsWith(p)) return true;
        return false;
    }
}
