using UnityEngine;

/// <summary>
/// Стихия урона. У игрока 5 школ магии (Fire, Ice, Wind, Lightning, Holy),
/// у врагов урон бывает обычным (None), огненным, ледяным, электрическим или теневым.
/// </summary>
public enum Element
{
    [Tooltip("Обычный (физический) урон")] None,
    [Tooltip("Огонь: поджигает (урон со временем), оставляет горящие лужи")] Fire,
    [Tooltip("Лёд: замедляет")] Ice,
    [Tooltip("Ветер: сильно отбрасывает, разносит чужие стихии по толпе")] Wind,
    [Tooltip("Молния: перескакивает на соседнюю цель, у игрока — блокирует магию")] Lightning,
    [Tooltip("Свет: добивает цель со стихией, силён против теней")] Holy,
    [Tooltip("Тень: пули проходят сквозь стены, укрытия и щит")] Shadow,
}

public static class Elements
{
    public static string Name(Element e)
    {
        switch (e)
        {
            case Element.Fire: return "Fire";
            case Element.Ice: return "Ice";
            case Element.Wind: return "Wind";
            case Element.Lightning: return "Lightning";
            case Element.Holy: return "Holy";
            case Element.Shadow: return "Shadow";
            default: return "Physical";
        }
    }

    /// <summary>Цвет подсветки врага со статусом и всплывающих надписей.</summary>
    public static Color Tint(Element e)
    {
        switch (e)
        {
            case Element.Fire: return new Color(1f, 0.55f, 0.3f);
            case Element.Ice: return new Color(0.55f, 0.85f, 1f);
            case Element.Wind: return new Color(0.6f, 1f, 0.8f);
            case Element.Lightning: return new Color(1f, 0.95f, 0.45f);
            case Element.Holy: return new Color(1f, 0.95f, 0.75f);
            case Element.Shadow: return new Color(0.6f, 0.5f, 0.9f);
            default: return Color.white;
        }
    }
}
