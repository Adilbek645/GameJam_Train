using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Вешается на кнопку / ползунок / галочку меню: звук при выделении и нажатии,
/// наведение мышью выделяет элемент (одна подсветка и для мыши, и для клавиатуры с геймпадом).
/// </summary>
[RequireComponent(typeof(Selectable))]
public class MenuSounds : MonoBehaviour, IPointerEnterHandler, ISelectHandler, ISubmitHandler, IPointerClickHandler
{
    [Tooltip("Звук при выделении (из Resources/Audio/Sfx), пусто — без звука")]
    public string selectSound = "ui_move";
    [Tooltip("Звук при нажатии, пусто — без звука")]
    public string clickSound = "ui_confirm";
    [Tooltip("Наведение мышью выделяет элемент")]
    public bool selectOnHover = true;

    /// <summary>Выделение кодом (при открытии окна) — без звука.</summary>
    public static bool Silent;

    Selectable selectable;

    void Awake() => selectable = GetComponent<Selectable>();

    public void OnPointerEnter(PointerEventData e)
    {
        if (!selectOnHover || selectable == null || !selectable.IsInteractable() || EventSystem.current == null) return;
        if (EventSystem.current.currentSelectedGameObject != gameObject) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnSelect(BaseEventData e)
    {
        if (!Silent && !string.IsNullOrEmpty(selectSound)) Sfx.Play(selectSound, 1f, 1f, 0.03f);
    }

    public void OnSubmit(BaseEventData e) => Click();

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left) Click();
    }

    void Click()
    {
        if (selectable == null || !selectable.IsInteractable() || string.IsNullOrEmpty(clickSound)) return;
        if (selectable is Slider) return; // у ползунка звук — при смене значения
        Sfx.Play(clickSound, 1f, 1f, 0f);
    }
}
