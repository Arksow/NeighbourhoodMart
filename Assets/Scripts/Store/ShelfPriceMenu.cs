using System;
using UnityEngine;
using UnityEngine.UI;

// Open a compact pricing card for the product on the selected shelf tag.
public sealed class ShelfPriceMenu : MonoBehaviour
{
    static readonly Color32 Panel = new Color32(22, 35, 36, 255);
    static readonly Color32 Tile = new Color32(33, 51, 51, 255);
    static readonly Color32 Input = new Color32(227, 241, 233, 255);
    static readonly Color32 Mint = new Color32(151, 230, 192, 255);
    static readonly Color32 Muted = new Color32(185, 205, 201, 255);
    static readonly Color32 Loss = new Color32(255, 171, 151, 255);

    GameObject panel;
    Font font;
    Text product;
    Image productImage;
    InputField amount;
    Text marketPrice;
    Text profit;
    Text feedback;
    Button okay;
    RetailPrice price;
    Action requestClose;
    public bool IsOpen => price != null;

    // Build the modal in the scene's existing price canvas.
    void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var backdrop = Box(transform, "Price Editor", 0, 0, 0, 0);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = Vector2.zero;
        backdrop.offsetMax = Vector2.zero;
        backdrop.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, .34f);
        panel = backdrop.gameObject;

        var card = Box(backdrop, "Pricing Card", 0, 0, 454, 260);
        card.gameObject.AddComponent<Image>().color = Panel;
        Label(card, "ENTER PRICE", 0, 99, 414, 34, 25, Color.white, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
        Box(card, "Header Divider", 0, 75, 414, 2).gameObject.AddComponent<Image>().color = Tile;

        var tile = Box(card, "Product", -140, 2, 134, 112);
        tile.gameObject.AddComponent<Image>().color = Tile;
        productImage = Box(tile, "Product Image", 0, 10, 82, 73).gameObject.AddComponent<Image>();
        productImage.preserveAspect = true;
        productImage.raycastTarget = false;
        product = Label(tile, "", 0, -40, 124, 25, 17, Color.white, TextAnchor.MiddleCenter);
        product.fontStyle = FontStyle.Bold;

        Label(card, "Market Price", 19, 42, 140, 24, 17, Muted);
        marketPrice = Label(card, "", 147, 42, 120, 24, 19, Color.white, TextAnchor.MiddleRight);
        Label(card, "Selling Price", 19, 0, 140, 28, 17, Color.white);
        var field = DefaultControls.CreateInputField(new DefaultControls.Resources());
        field.name = "Selling Price";
        var fieldRect = (RectTransform)field.transform;
        fieldRect.SetParent(card, false);
        fieldRect.sizeDelta = new Vector2(112, 38);
        fieldRect.anchoredPosition = new Vector2(151, 0);
        var fieldFace = field.GetComponent<Image>();
        fieldFace.color = Input;
        fieldFace.type = Image.Type.Simple;
        amount = field.GetComponent<InputField>();
        amount.targetGraphic = fieldFace;
        amount.customCaretColor = true;
        amount.caretColor = Panel;
        amount.textComponent.font = font;
        amount.textComponent.fontSize = 19;
        amount.textComponent.color = Panel;
        amount.textComponent.alignment = TextAnchor.MiddleRight;
        // The stock padding leaves too little height for this font at some UI scales.
        amount.textComponent.rectTransform.offsetMin = new Vector2(9, 3);
        amount.textComponent.rectTransform.offsetMax = new Vector2(-9, -3);
        amount.textComponent.verticalOverflow = VerticalWrapMode.Overflow;
        amount.textComponent.horizontalOverflow = HorizontalWrapMode.Overflow;
        amount.characterLimit = 7;
        amount.contentType = InputField.ContentType.DecimalNumber;
        ((Text)amount.placeholder).text = "";
        ((Text)amount.placeholder).font = font;
        ((Text)amount.placeholder).alignment = TextAnchor.MiddleRight;
        amount.onValueChanged.AddListener(_ => RefreshValidation());

        Label(card, "Profit", 19, -41, 140, 24, 17, Color.white).fontStyle = FontStyle.Bold;
        profit = Label(card, "", 147, -41, 120, 24, 19, Mint, TextAnchor.MiddleRight);
        profit.fontStyle = FontStyle.Bold;
        feedback = Label(card, "", 0, -69, 414, 22, 14, Loss, TextAnchor.MiddleCenter);
        okay = ActionButton(card, "OKAY", 0, -101, 120, Mint, Panel, Save);
        panel.SetActive(false);
    }

    // Show the current price and product from the selected shelf.
    public void Open(RetailPrice selectedPrice, Action onClose)
    {
        price = selectedPrice;
        requestClose = onClose;
        product.text = price.ProductName;
        productImage.sprite = price.ProductImage;
        productImage.enabled = price.ProductImage != null;
        marketPrice.text = StockOrderingMenu.Money(price.UnitCostCents);
        panel.SetActive(true);
        amount.SetTextWithoutNotify(price.EditableAmount);
        amount.ForceLabelUpdate();
        RefreshValidation();
        amount.Select();
        amount.ActivateInputField();
    }

    // Validate the draft and preview the difference between selling and market prices.
    void RefreshValidation()
    {
        if (price == null)
        {
            return;
        }

        bool valid = RetailPrice.TryParseAmount(amount.text, out int sellingCents);
        int margin = sellingCents - price.UnitCostCents;
        profit.text = valid ? StockOrderingMenu.Money(margin) : "—";
        profit.color = !valid ? Muted : margin < 0 ? Loss : margin > 0 ? Mint : Color.white;
        feedback.text = valid ? "" : "Enter 0.00 to 9999.99 with up to two decimal places.";
        okay.interactable = valid;
    }

    // Apply the shared price only when the player confirms the edit.
    void Save()
    {
        if (price != null && price.TrySet(amount.text))
        {
            requestClose?.Invoke();
        }
    }

    // Cancel or finish the session without leaving the input field selected.
    public void Close()
    {
        price = null;
        requestClose = null;
        amount.DeactivateInputField();
        panel.SetActive(false);
    }

    // Keep card elements centered in their own parent box.
    static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    Text Label(Transform parent, string title, float x, float y, float width, float height, int size,
        Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var text = Box(parent, title, x, y, width, height).gameObject.AddComponent<Text>();
        text.text = title;
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    Button ActionButton(Transform parent, string title, float x, float y, float width, Color background, Color ink, Action act)
    {
        var box = Box(parent, title, x, y, width, 36);
        var face = box.gameObject.AddComponent<Image>();
        face.color = background;
        var button = box.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.onClick.AddListener(() => act());
        Label(box, title, 0, 0, width, 36, 16, ink, TextAnchor.MiddleCenter);
        return button;
    }
}
