using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Present one daily cash report for normal closing and either ending.
internal sealed class StoreDayReport
{
    const int RowSpacing = 24;

    static readonly Color32 Panel = new Color32(22, 35, 36, 255);
    static readonly Color32 Row = new Color32(34, 50, 51, 255);
    static readonly Color32 Muted = new Color32(177, 196, 191, 255);
    static readonly Color32 Accent = new Color32(151, 230, 192, 255);
    static readonly Color32 Loss = new Color32(255, 111, 111, 255);

    readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    readonly GameObject root;
    readonly Text title;
    readonly Text subtitle;
    readonly Text[] values = new Text[8];
    readonly GameObject unlockRow;
    readonly RectTransform rentRow;
    readonly RectTransform totals;
    readonly Text net;
    readonly Text buttonLabel;
    readonly Button button;
    Action dismiss;

    // Group activity, money and the net result in one centered, scalable panel.
    public StoreDayReport(Transform uiRoot)
    {
        root = new GameObject("Store Day Report", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
        root.transform.SetParent(uiRoot, false);
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        root.GetComponent<Canvas>().sortingOrder = 150;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 540);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, .77f);

        RectTransform panel = Box(root.transform, "Daily Summary", 0, 0, 520, 424);
        panel.gameObject.AddComponent<Image>().color = Panel;
        title = Label(panel, "", 0, 156, 450, 42, 34, Color.white, TextAnchor.MiddleCenter);
        subtitle = Label(panel, "", 0, 118, 450, 36, 16, Muted, TextAnchor.MiddleCenter);

        string[] captions = { "Customer Entered", "Checkout Completed", "Missing Product", "Expensive Product",
            "Income", "Bought Product Cost", "Unlock Product Cost", "Weekly Rent" };
        for (int i = 0; i < captions.Length; i++)
        {
            float y = 85 - RowSpacing * i - (i >= 4 ? 7 : 0);
            var line = Box(panel, captions[i], 0, y, 450, 22);
            line.gameObject.AddComponent<Image>().color = Row;
            Label(line, captions[i], -52, 0, 316, 30, 17, Muted, TextAnchor.MiddleLeft);
            values[i] = Label(line, "", 141, 0, 140, 30, 18, Color.white, TextAnchor.MiddleRight);
        }
        unlockRow = values[6].transform.parent.gameObject;
        rentRow = (RectTransform)values[7].transform.parent;

        totals = Box(panel, "Total and Action", 0, -100, 450, 34);
        Label(totals, "Profit/Loss", -118, 0, 212, 34, 19, Color.white, TextAnchor.MiddleLeft);
        net = Label(totals, "", 122, 0, 184, 34, 26, Accent, TextAnchor.MiddleRight);
        var control = Box(totals, "Continue or Restart", 0, -52, 186, 44);
        var buttonFace = control.gameObject.AddComponent<Image>();
        buttonFace.color = Accent;
        button = control.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonFace;
        button.onClick.AddListener(() => dismiss?.Invoke());
        buttonLabel = Label(control, "", 0, 0, 166, 44, 20, Panel, TextAnchor.MiddleCenter);
        root.SetActive(false);
    }

    // Fill the report from the actual checkout and purchasing activity.
    public void Show(int day, string heading, string detail, int visitors, int checkouts, int missing, int overpriced,
        int income, int stockCosts, int unlockCosts, int rent, string action, Action close)
    {
        dismiss = close;
        title.text = heading;
        subtitle.text = string.IsNullOrEmpty(detail) ? $"Day {day}" : $"Day {day}  ·  {detail}";
        values[0].text = visitors.ToString();
        values[1].text = checkouts.ToString();
        values[2].text = missing.ToString();
        values[3].text = overpriced.ToString();
        ShowMoney(values[4], income);
        ShowMoney(values[5], -stockCosts);
        ShowMoney(values[6], -unlockCosts);
        ShowMoney(values[7], -rent);
        bool showUnlockCost = unlockCosts > 0;
        bool showRent = rent > 0;
        unlockRow.SetActive(showUnlockCost);
        rentRow.gameObject.SetActive(showRent);
        // Close up the space when either optional expense is absent.
        rentRow.anchoredPosition = new Vector2(0, -66 - (showUnlockCost ? RowSpacing : 0));
        totals.anchoredPosition = new Vector2(0, -76 - (showUnlockCost ? RowSpacing : 0) - (showRent ? RowSpacing : 0));
        ShowMoney(net, income - stockCosts - unlockCosts - rent);
        buttonLabel.text = action;
        root.SetActive(true);
        button.Select();
    }

    // Color credits and zero amounts green, and show debits in red with their minus sign.
    static void ShowMoney(Text label, int cents)
    {
        label.text = StockOrderingMenu.Money(cents);
        label.color = cents >= 0 ? Accent : Loss;
    }

    public void Hide()
    {
        dismiss = null;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
        root.SetActive(false);
    }

    // Keep report geometry and non-interactive labels consistent.
    static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    Text Label(Transform parent, string caption, float x, float y, float width, float height,
        int size, Color color, TextAnchor alignment)
    {
        var label = Box(parent, "Text", x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.text = caption;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }
}
