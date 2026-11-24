using UnityEngine;
using UnityEngine.UI;

// Create and update the two printed product labels on a stock carton.
sealed class StockCartonLabel
{
    static readonly Color32 Paper = new Color32(255, 251, 232, 255);
    static readonly Color32 Ink = new Color32(25, 43, 48, 255);

    readonly Text[] amounts = new Text[2];

    // Build two outward-facing labels with the matching product picture and name.
    public static StockCartonLabel Attach(BoxCollider box, string product, int units, Sprite picture)
    {
        var label = new StockCartonLabel();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        for (int side = -1; side <= 1; side += 2)
        {
            var face = new GameObject("Stock Label", typeof(RectTransform), typeof(Canvas));
            face.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = face.GetComponent<RectTransform>();
            rect.SetParent(box.transform, false);
            rect.localPosition = box.center + new Vector3(0, side * (box.size.y * .5f + .00008f), -box.size.z * .08f);
            rect.localRotation = Quaternion.LookRotation(Vector3.down * side, Vector3.forward);
            rect.sizeDelta = new Vector2(220, 82);
            rect.localScale = Vector3.one * (box.size.x * .70f / rect.sizeDelta.x);

            AddImage(rect, "Paper", rect.sizeDelta, Vector2.zero).color = Paper;
            Image icon = AddImage(rect, "Product Image", new Vector2(79, 76), new Vector2(-66, 0));
            icon.sprite = picture;
            icon.preserveAspect = true;
            AddText(rect, font, product, new Vector2(120, 42), new Vector2(40, 11), 23, FontStyle.Bold);
            label.amounts[(side + 1) / 2] = AddText(rect, font, "", new Vector2(120, 25), new Vector2(40, -22), 17, FontStyle.Normal);
        }
        label.UpdateAmount(units);
        return label;
    }

    // Refresh both printed quantities after taking stock from the carton.
    public void UpdateAmount(int units)
    {
        foreach (Text amount in amounts)
        {
            amount.text = $"{units} units";
        }
    }

    // Add a centered element to the paper label.
    static RectTransform Element(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    // Add a non-interactive image for the paper or product art.
    static Image AddImage(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var image = Element(parent, name, size, position).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    // Format legible product text without intercepting player input.
    static Text AddText(Transform parent, Font font, string value, Vector2 size, Vector2 position, int fontSize, FontStyle style)
    {
        var text = Element(parent, "Label Text", size, position).gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = Ink;
        text.alignment = TextAnchor.MiddleLeft;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 13;
        text.resizeTextMaxSize = fontSize;
        text.raycastTarget = false;
        return text;
    }
}
