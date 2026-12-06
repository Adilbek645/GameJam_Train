using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Кнопки: обычная — тёмная со светлой подписью, выбранная — светлая (неоновая) со стрелкой,
/// поэтому подпись на выбранной кнопке становится тёмной. Вешается сам на все кнопки окон меню (MenuWindow).
/// </summary>
[RequireComponent(typeof(Selectable))]
public class ButtonTextTint : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    public static readonly Color DarkText = new Color(0.03f, 0.06f, 0.14f); // тёмно-синяя — на светлой неоновой кнопке

    Text[] labels;
    Color[] normal;
    bool selected, hovered;

    void Awake()
    {
        labels = GetComponentsInChildren<Text>(true);
        normal = new Color[labels.Length];
        for (int i = 0; i < labels.Length; i++) normal[i] = labels[i].color;
    }

    void OnEnable() { selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject; hovered = false; Apply(); }
    void OnDisable() { selected = hovered = false; Apply(); }

    public void OnSelect(BaseEventData e) { selected = true; Apply(); }
    public void OnDeselect(BaseEventData e) { selected = false; Apply(); }
    public void OnPointerEnter(PointerEventData e) { hovered = true; Apply(); }
    public void OnPointerExit(PointerEventData e) { hovered = false; Apply(); }

    void Apply()
    {
        if (labels == null) return;
        var sel = GetComponent<Selectable>();
        bool lit = (selected || hovered) && sel != null && sel.IsInteractable();
        for (int i = 0; i < labels.Length; i++)
            if (labels[i] != null) labels[i].color = lit ? DarkText : normal[i];
    }

    /// <summary>Повесить на все кнопки внутри root.</summary>
    public static void AddTo(Transform root)
    {
        foreach (var b in root.GetComponentsInChildren<Button>(true))
            if (b.GetComponent<ButtonTextTint>() == null) b.gameObject.AddComponent<ButtonTextTint>();
    }
}
