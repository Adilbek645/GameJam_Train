using UnityEditor;

/// <summary>
/// Атласы анимированного фона меню (Resources/MenuBackdrop): чёткие пиксели, без сжатия и мипмапов,
/// не спрайты — кадры режет MenuBackdrop.Sprite.Create.
/// </summary>
class MenuBackdropImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace("\\", "/").Contains("/Resources/MenuBackdrop/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.filterMode = UnityEngine.FilterMode.Point;
        ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 2048;
    }
}
