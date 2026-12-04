using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ссылки на арт интерфейса забега (Assets/Art/UI) и список всех заклинаний.
/// Лежит в Resources/RunArt.asset, заполняется автоматически (Editor/RunArtSetup).
/// </summary>
public class RunArt : ScriptableObject
{
    public List<Sprite> sprites = new List<Sprite>();
    public List<Texture2D> textures = new List<Texture2D>();
    public List<SpellDefinition> spells = new List<SpellDefinition>();
    public Material spriteMaterial;

    static RunArt instance;
    Dictionary<string, Sprite> spriteMap;
    Dictionary<string, Texture2D> textureMap;

    public static RunArt I
    {
        get
        {
            if (instance == null) instance = Resources.Load<RunArt>("RunArt");
            if (instance == null) instance = CreateInstance<RunArt>(); // нет ассета — пустой, UI нарисуется плашками
            return instance;
        }
    }

    public static Sprite Sprite(string name)
    {
        var a = I;
        if (a.spriteMap == null)
        {
            a.spriteMap = new Dictionary<string, Sprite>();
            foreach (var s in a.sprites) if (s != null) a.spriteMap[s.name] = s;
        }
        if (string.IsNullOrEmpty(name)) return null;
        a.spriteMap.TryGetValue(name, out var sprite);
        return sprite;
    }

    public static Texture2D Texture(string name)
    {
        var a = I;
        if (a.textureMap == null)
        {
            a.textureMap = new Dictionary<string, Texture2D>();
            foreach (var t in a.textures) if (t != null) a.textureMap[t.name] = t;
        }
        a.textureMap.TryGetValue(name, out var tex);
        return tex;
    }
}
