using UnityEngine;
using UnityEngine.UI;

/// <summary>Plays the text-free menu loop on the 320x180 pixel grid.</summary>
public sealed class MainMenuBackdrop : MonoBehaviour
{
    const int Width = 320, Height = 180;
    const int Columns = 6, Rows = 8, Padding = 1;
    const int FramesPerSheet = Columns * Rows, Sheets = 4;
    const double SecondsPerFrame = 0.08;
    readonly Texture2D[] atlases = new Texture2D[Sheets];
    RawImage image;
    double openedAt;
    int currentFrame = -1;

    public static void Attach(Transform parent)
    {
        if (parent == null) return;
        var node = UIKit.Stretch(parent, "WeatherLoop");
        var backdrop = node.gameObject.AddComponent<MainMenuBackdrop>();
        if (!backdrop.Load())
        {
            Destroy(node.gameObject);
            return;
        }
        for (int i = 0; i < parent.childCount; i++)
        {
            var child = parent.GetChild(i);
            if (child != node) child.gameObject.SetActive(false);
        }
    }

    bool Load()
    {
        for (int i = 0; i < Sheets; i++)
        {
            var sheet = Resources.Load<Texture2D>($"TrainHellWeather/train_weather_{i}");
            if (sheet == null || sheet.width != Columns * (Width + 2 * Padding) || sheet.height != Rows * (Height + 2 * Padding))
                return false;
            atlases[i] = sheet;
        }
        image = gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        var aspect = gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        aspect.aspectRatio = (float)Width / Height;
        openedAt = Time.unscaledTimeAsDouble;
        SetFrame(0);
        return true;
    }

    void Update()
    {
        if (image == null) return;
        int frame = (int)((Time.unscaledTimeAsDouble - openedAt) / SecondsPerFrame) % (FramesPerSheet * Sheets);
        if (frame != currentFrame) SetFrame(frame);
    }

    void SetFrame(int frame)
    {
        currentFrame = frame;
        int cell = frame % FramesPerSheet;
        var sheet = atlases[frame / FramesPerSheet];
        int x = cell % Columns * (Width + 2 * Padding) + Padding;
        int y = sheet.height - (cell / Columns * (Height + 2 * Padding) + Padding) - Height;
        image.texture = sheet;
        image.uvRect = new Rect((float)x / sheet.width, (float)y / sheet.height,
            (float)Width / sheet.width, (float)Height / sheet.height);
    }
}
