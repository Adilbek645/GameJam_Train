using UnityEngine;
using UnityEngine.UI;

/// <summary>Покадровая анимация Image (колёса, огонь, мигание). Работает и на паузе.</summary>
[RequireComponent(typeof(Image))]
public class UISpriteCycle : MonoBehaviour
{
    public Sprite[] frames;
    [Tooltip("Кадров в секунду")]
    public float fps = 10f;
    [Tooltip("Сдвиг начального кадра")]
    public int startFrame;

    Image image;

    void Awake() => image = GetComponent<Image>();

    void Update()
    {
        if (frames == null || frames.Length == 0) return;
        int i = (Mathf.FloorToInt(Time.unscaledTime * fps) + startFrame) % frames.Length;
        if (frames[i] != null && image.sprite != frames[i]) image.sprite = frames[i];
    }
}
