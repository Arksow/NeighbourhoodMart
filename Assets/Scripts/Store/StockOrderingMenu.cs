using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// Build the stock catalog panel and show order feedback during gameplay.
public sealed class StockOrderingMenu : MonoBehaviour
{
    static readonly Color32 Panel = new Color32(22, 35, 36, 255);
    static readonly Color32 Row = new Color32(34, 50, 51, 255);
    static readonly Color32 Muted = new Color32(177, 196, 191, 255);
    static readonly Color32 Accent = new Color32(151, 230, 192, 255);

    [SerializeField] Transform uiRoot;

    Font font;
    GameObject canvasRoot;
    Text cash;
    Text feedback;
    Action close;

    // Build the panel, product rows and buttons from the terminal catalog.
    public void Initialize(StockOrderingTerminal.Product[] products, Action<int> buy)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvasRoot = new GameObject("Stock Ordering Menu", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        // Keep the generated catalog with the scene UI.
        canvasRoot.transform.SetParent(uiRoot, false);
        canvasRoot.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvasRoot.GetComponent<Canvas>().sortingOrder = 110;
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 540);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        Image shade = canvasRoot.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, .7f);
        RectTransform panel = Rect(canvasRoot.transform, "Order Panel", 0, 0, 620, 426);
        panel.gameObject.AddComponent<Image>().color = Panel;
        // Center the shop title between the balance and the close button.
        Label(panel, "Order stock", 0, 172, 252, 40, 30, Color.white, TextAnchor.MiddleCenter);
        cash = Label(panel, "", -202, 171, 142, 32, 17, Accent);
        Button(panel, "Close", 240, 172, 80, 36, Row, Color.white, () => close?.Invoke());
        Label(panel, "Cartons drop outside to the right of the entrance.", 0, 130, 560, 24, 16, Muted);

        for (int i = 0; i < products.Length; i++)
        {
            int index = i;
            var product = products[i];
            RectTransform row = Rect(panel, product.Name, 0, 81 - i * 63, 560, 54);
            row.gameObject.AddComponent<Image>().color = Row;
            // Show the same stock image used on the carton and carry HUD.
            Image icon = Rect(row, "Product Image", -240, 0, 42, 42).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.sprite = product.Image;
            icon.enabled = product.Image != null;
            Label(row, product.Name, -120, 0, 184, 34, 18, Color.white);
            Label(row, $"{product.Units} units", 47, 0, 96, 34, 15, Muted);
            Button(row, $"Buy  {Money(product.Cost)}", 190, 0, 146, 36, Accent, Panel, () => buy(index));
        }

        feedback = Label(panel, "", 0, -164, 560, 48, 16, Accent);
        canvasRoot.SetActive(false);
    }

    // Show the current balance and connect the close callback.
    public void Open(int balance, Action onClose)
    {
        close = onClose;
        ShowBalance(balance, "");
        canvasRoot.SetActive(true);
    }

    // Hide the canvas and clear the callback for this visit.
    public void Close()
    {
        if (canvasRoot != null)
        {
            canvasRoot.SetActive(false);
        }
        close = null;
    }

    // Refresh the cash amount and the latest order result.
    public void ShowBalance(int balance, string message)
    {
        cash.text = $"Cash  {Money(balance)}";
        feedback.text = message;
    }

    // Format integer cents for display without changing stored prices.
    internal static string Money(int cents)
    {
        return "$" + (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    }

    // Create a UI element using coordinates within the parent panel.
    static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    // Add display text that leaves pointer input available to nearby buttons.
    Text Label(Transform parent, string caption, float x, float y, float width, float height,
        int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        Text label = Rect(parent, "Label", x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.text = caption;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    // Create a clickable menu control and bind its action.
    void Button(Transform parent, string caption, float x, float y, float width, float height,
        Color background, Color foreground, Action action)
    {
        RectTransform rect = Rect(parent, caption, x, y, width, height);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = background;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        Label(rect, caption, 0, 0, width, height, 16, foreground, TextAnchor.MiddleCenter);
    }

    // Clean up the separate screen-space canvas when the terminal is removed.
    void OnDestroy()
    {
        if (canvasRoot != null)
        {
            Destroy(canvasRoot);
        }
    }
}
