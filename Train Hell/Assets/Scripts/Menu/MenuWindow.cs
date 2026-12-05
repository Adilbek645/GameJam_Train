using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Окно меню (главное меню, настройки, управление, пауза). Открывается — выделяет первую кнопку
/// (чтобы работали клавиатура и геймпад), Esc / B на геймпаде — «Назад».
/// Окна складываются в стопку: «Назад» закрывает только верхнее.
/// Внешний вид окна меняй как хочешь — скрипту нужны только ссылки ниже.
/// </summary>
public class MenuWindow : MonoBehaviour
{
    [Tooltip("Что выделить при открытии (для клавиатуры и геймпада)")]
    public Selectable firstSelected;
    [Tooltip("Кнопка «Назад» — закрывает окно (можно оставить пустым)")]
    public Button backButton;
    [Tooltip("Закрывать по Esc / B на геймпаде")]
    public bool closeOnCancel = true;
    [Tooltip("Звук при открытии (из Resources/Audio/Sfx), пусто — без звука")]
    public string openSound = "ui_open";

    public UnityEvent onOpened = new UnityEvent();
    public UnityEvent onClosed = new UnityEvent();

    static readonly List<MenuWindow> stack = new List<MenuWindow>();
    public static MenuWindow Top => stack.Count > 0 ? stack[stack.Count - 1] : null;
    public bool IsOpen => stack.Contains(this);

    Action closed;
    int openedFrame;

    protected virtual void Awake()
    {
        ButtonTextTint.AddTo(transform); // тёмная подпись на светлой выбранной кнопке
        if (backButton != null) backButton.onClick.AddListener(Close);
    }

    /// <summary>Показать окно. onClose вызывается, когда окно закроют («Назад» или Esc).</summary>
    public void Open(Action onClose = null)
    {
        closed = onClose;
        gameObject.SetActive(true);
        stack.Remove(this);
        stack.Add(this);
        openedFrame = Time.frameCount;
        SelectFirst();
        if (!string.IsNullOrEmpty(openSound)) Sfx.Play(openSound, 0.7f, 1f, 0f);
        onOpened.Invoke();
    }

    /// <summary>Открыть из кнопки (без обратного вызова).</summary>
    public void Open() => Open(null);

    /// <summary>Закрыть («Назад»): вызывает onClose того, кто открыл.</summary>
    public void Close()
    {
        if (!IsOpen && !gameObject.activeSelf) return;
        Hide();
        onClosed.Invoke();
        var c = closed;
        closed = null;
        c?.Invoke();
    }

    /// <summary>Спрятать без обратного вызова (переход в другое окно).</summary>
    public void Hide()
    {
        stack.Remove(this);
        gameObject.SetActive(false);
    }

    public void SelectFirst()
    {
        var es = EventSystem.current;
        if (es == null) return;
        var target = firstSelected != null && firstSelected.gameObject.activeInHierarchy && firstSelected.IsInteractable()
            ? firstSelected
            : GetComponentInChildren<Selectable>();
        if (target == null) return;
        MenuSounds.Silent = true;
        es.SetSelectedGameObject(null);
        es.SetSelectedGameObject(target.gameObject);
        MenuSounds.Silent = false;
    }

    protected virtual void Update()
    {
        if (Top != this) return;

        // Мышью кликнули мимо кнопок — вернуть выделение, чтобы клавиатура и геймпад не «терялись»
        var es = EventSystem.current;
        if (es != null)
        {
            var sel = es.currentSelectedGameObject;
            if (sel == null || !sel.activeInHierarchy || !sel.transform.IsChildOf(transform)) SelectFirst();
        }

        if (closeOnCancel && Time.frameCount != openedFrame && CancelPressed())
        {
            Sfx.Play("ui_move", 0.8f, 0.85f, 0f);
            Close();
        }
    }

    public static bool CancelPressed()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        return (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
    }

    protected virtual void OnDisable() => stack.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => stack.Clear();
}
