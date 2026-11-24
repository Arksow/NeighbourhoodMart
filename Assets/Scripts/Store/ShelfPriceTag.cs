using UnityEngine;
using UnityEngine.UI;

// Display a product's unit and carton prices on a shelf tag that the player can aim at.
public sealed class ShelfPriceTag : MonoBehaviour
{
    public RetailPrice Price { get; private set; }
    Text unit;
    Text carton;

    // Build a small world-space label and give its face a collider for click targeting.
    public static ShelfPriceTag Place(Transform section, Vector3 position, Quaternion rotation, RetailPrice price)
    {
        var label = new GameObject("Shelf Price Tag", typeof(RectTransform), typeof(Canvas), typeof(BoxCollider));
        var rect = label.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(274, 68);
        rect.localScale = Vector3.one * .001f;
        rect.SetPositionAndRotation(position, rotation * Quaternion.Euler(0f, 180f, 0f));
        rect.SetParent(section, true);

        label.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        label.GetComponent<BoxCollider>().size = new Vector3(274, 68, 7);
        var paper = label.AddComponent<Image>();
        paper.color = new Color32(240, 246, 226, 255);
        paper.raycastTarget = false;

        var tag = label.AddComponent<ShelfPriceTag>();
        tag.Price = price;
        AddLine(rect, "Product Name", 19, 21, FontStyle.Bold).text = price.ProductName;
        tag.unit = AddLine(rect, "Unit Price", -2, 20, FontStyle.Bold);
        tag.carton = AddLine(rect, "Carton Price", -22, 16, FontStyle.Normal);
        price.Changed += tag.UpdatePrices;
        tag.UpdatePrices();
        return tag;
    }

    // Render the current shared price whenever it changes.
    void UpdatePrices()
    {
        unit.text = $"{Price.UnitPrice} / unit";
        carton.text = $"{Price.CartonPrice} / carton";
    }

    // Keep each line centered within the row label.
    static Text AddLine(Transform parent, string name, int y, int fontSize, FontStyle style)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(262, 23);
        rect.anchoredPosition = new Vector2(0f, y);
        var line = rect.gameObject.AddComponent<Text>();
        line.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        line.fontSize = fontSize;
        line.fontStyle = style;
        line.alignment = TextAnchor.MiddleCenter;
        line.verticalOverflow = VerticalWrapMode.Overflow;
        line.color = new Color32(25, 43, 48, 255);
        line.raycastTarget = false;
        return line;
    }

    // Unsubscribe when the shelf item or scene is removed.
    void OnDestroy()
    {
        if (Price != null)
        {
            Price.Changed -= UpdatePrices;
        }
    }
}
