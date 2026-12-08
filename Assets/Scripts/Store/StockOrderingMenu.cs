using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// Build a supplier cart from the catalog and check out the cartons together.
public sealed class StockOrderingMenu : MonoBehaviour
{
    static readonly Color32 Panel = new Color32(22, 35, 36, 255);
    static readonly Color32 Tile = new Color32(38, 55, 55, 255);
    static readonly Color32 SelectedTile = new Color32(50, 79, 68, 255);
    static readonly Color32 LockedTile = new Color32(55, 57, 58, 255);
    static readonly Color32 SelectedLockedTile = new Color32(81, 83, 84, 255);
    static readonly Color32 DetailPanel = new Color32(28, 45, 45, 255);
    static readonly Color32 ImageWell = new Color32(210, 225, 214, 255);
    static readonly Color32 Muted = new Color32(192, 209, 202, 255);
    static readonly Color32 Accent = new Color32(151, 230, 192, 255);

    const int Columns = 4;
    const int TileHeight = 151;
    const int TileGap = 12;
    const int CartRowHeight = 28;

    [SerializeField] Transform uiRoot;
    [SerializeField] Sprite lockIcon;

    StockOrderingTerminal.Product[] catalog;
    bool[] unlockedProducts;
    GameObject[] lockedBadges;
    Font font;
    GameObject canvasRoot;
    ScrollRect catalogScroll;
    Image[] tileBackgrounds;
    Image productImage;
    GameObject previewBackground;
    Text productName;
    GameObject productSpecs;
    Text units;
    RectTransform cartRows;
    ScrollRect cartScroll;
    Text[] cartQuantities;
    Text emptyCart;
    Text totalLabel;
    Button checkoutButton;
    Button clearButton;
    int[] quantities;
    int cartTotal;
    int cartCount;
    Text cash;
    Text cashWarning;
    Action close;
    Func<int, int, bool> unlock;
    Func<int[], bool> buy;
    int selected = -1;
    int balance;

    // Build the catalog and detail panel under the same HUD root as the other menus.
    public void Initialize(StockOrderingTerminal.Product[] products, bool[] unlocked,
        Func<int, int, bool> unlockProduct, Func<int[], bool> buyProduct)
    {
        catalog = products;
        unlockedProducts = unlocked;
        unlock = unlockProduct;
        quantities = new int[products.Length];
        buy = buyProduct;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvasRoot = new GameObject("Stock Ordering Menu", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRoot.transform.SetParent(uiRoot, false);
        canvasRoot.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvasRoot.GetComponent<Canvas>().sortingOrder = 110;
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 540);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, .68f);

        RectTransform panel = Rect(canvasRoot.transform, "Order Panel", 0, 0, 880, 432);
        panel.gameObject.AddComponent<Image>().color = Panel;
        var title = Label(panel, "SHOP", -289, 176, 258, 40, 32, Color.white);
        title.fontStyle = FontStyle.Bold;
        cashWarning = Label(panel, "Not enough cash", 0, 175, 220, 28, 18,
            new Color32(255, 139, 127, 255), TextAnchor.MiddleCenter);
        cashWarning.fontStyle = FontStyle.Bold;
        cashWarning.enabled = false;
        cash = Label(panel, "", 233, 175, 192, 28, 18, Accent, TextAnchor.MiddleRight);
        var closeButton = Control(panel, "Close", 374, 175, 88, 36, Tile, () => close?.Invoke());
        Label(closeButton.transform, "Close", 0, 0, 88, 36, 16, Color.white, TextAnchor.MiddleCenter);
        Rect(panel, "Header Line", 0, 147, 836, 2).gameObject.AddComponent<Image>().color = Tile;

        BuildCatalog(panel);
        BuildOverview(panel);
        Select(-1);
        RefreshCart();
        canvasRoot.SetActive(false);
    }

    // Lay out product cards in a scrollable four-column catalog.
    void BuildCatalog(RectTransform panel)
    {
        var viewport = Rect(panel, "Product Catalog", -149, -28, 540, 326);
        viewport.gameObject.AddComponent<RectMask2D>();
        catalogScroll = viewport.gameObject.AddComponent<ScrollRect>();
        catalogScroll.viewport = viewport;
        catalogScroll.horizontal = false;
        catalogScroll.movementType = ScrollRect.MovementType.Clamped;
        catalogScroll.scrollSensitivity = 72f;
        BuildCatalogScrollbar(panel);

        var content = Rect(viewport, "Product Grid", 0, 0, 540, CatalogHeight(catalog.Length));
        content.anchorMin = content.anchorMax = new Vector2(.5f, 1f);
        content.pivot = new Vector2(.5f, 1f);
        catalogScroll.content = content;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        grid.cellSize = new Vector2(126, TileHeight);
        grid.spacing = new Vector2(TileGap, TileGap);

        tileBackgrounds = new Image[catalog.Length];
        lockedBadges = new GameObject[catalog.Length];
        for (int i = 0; i < catalog.Length; i++)
        {
            int index = i;
            var product = catalog[i];
            Button tile = Control(content, product.Name, 0, 0, 126, TileHeight, LockedTile, () => OnProductClick(index));
            tileBackgrounds[i] = tile.image;
            var art = Rect(tile.transform, "Product Art", 0, 28, 102, 76);
            art.gameObject.AddComponent<Image>().color = DetailPanel;
            SetSprite(ProductImage(art, 85, 67), product.Image);
            // A dimmed image and padlock distinguish the unlock fee from the carton price.
            var badge = Rect(art, "Locked Badge", 0, 0, 102, 76);
            var overlay = badge.gameObject.AddComponent<Image>();
            overlay.color = new Color32(33, 34, 36, 208);
            overlay.raycastTarget = false;
            var padlock = ProductImage(badge, 30, 30);
            padlock.rectTransform.anchoredPosition = new Vector2(0, 9);
            SetSprite(padlock, lockIcon);
            Label(badge, $"Unlock {Money(product.UnlockCost)}", 0, -21, 102, 20, 12, Color.white, TextAnchor.MiddleCenter)
                .fontStyle = FontStyle.Bold;
            lockedBadges[i] = badge.gameObject;
            lockedBadges[i].SetActive(!unlockedProducts[i]);
            var nameLabel = Label(tile.transform, product.Name, 0, -24, 118, 26, 17, Color.white, TextAnchor.MiddleCenter);
            nameLabel.fontStyle = FontStyle.Bold;
            FitName(nameLabel);
            Label(tile.transform, Money(product.Cost), 0, -53, 118, 24, 14, Muted, TextAnchor.MiddleCenter);
        }
    }

    // Offer a visible scroll thumb beside the grid when its content exceeds the viewport.
    void BuildCatalogScrollbar(RectTransform panel)
    {
        var track = Rect(panel, "Catalog Scrollbar", 129, -28, 8, 326);
        track.gameObject.AddComponent<Image>().color = Tile;
        var bar = track.gameObject.AddComponent<Scrollbar>();
        var sliding = Rect(track, "Sliding Area", 0, 0, 0, 0);
        sliding.anchorMin = Vector2.zero;
        sliding.anchorMax = Vector2.one;
        sliding.offsetMin = new Vector2(1, 1);
        sliding.offsetMax = new Vector2(-1, -1);
        var handle = Rect(sliding, "Handle", 0, 0, 0, 0);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        var thumb = handle.gameObject.AddComponent<Image>();
        thumb.color = Accent;
        bar.handleRect = handle;
        bar.targetGraphic = thumb;
        bar.direction = Scrollbar.Direction.BottomToTop;
        catalogScroll.verticalScrollbar = bar;
        catalogScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    static int CatalogHeight(int count)
    {
        int rows = (count + Columns - 1) / Columns;
        return Mathf.Max(0, rows * (TileHeight + TileGap) - TileGap);
    }

    static void FitName(Text name)
    {
        name.resizeTextForBestFit = true;
        name.resizeTextMinSize = 11;
        name.resizeTextMaxSize = name.fontSize;
    }

    // Keep the selected product above the scrollable list of ordered cartons.
    void BuildOverview(RectTransform panel)
    {
        var overview = Rect(panel, "Product Overview", 277, -28, 282, 326);
        overview.gameObject.AddComponent<Image>().color = DetailPanel;
        var art = Rect(overview, "Preview Background", -88, 105, 70, 72);
        previewBackground = art.gameObject;
        previewBackground.AddComponent<Image>().color = ImageWell;
        productImage = ProductImage(art, 62, 64);
        productName = Label(overview, "", 44, 119, 158, 27, 22, Color.white);
        productName.fontStyle = FontStyle.Bold;
        FitName(productName);

        var specs = Rect(overview, "Product Details", 44, 92, 158, 20);
        productSpecs = specs.gameObject;
        units = Label(specs, "", 0, 0, 158, 20, 15, Muted);

        Rect(overview, "Cart Divider", 0, 59, 246, 2).gameObject.AddComponent<Image>().color = Tile;
        Label(overview, "Order cart", -60, 41, 126, 28, 19, Color.white).fontStyle = FontStyle.Bold;
        clearButton = Control(overview, "Clear Cart", 94, 41, 58, 24, Tile, ClearCart);
        Label(clearButton.transform, "Clear", 0, 0, 58, 24, 14, Color.white, TextAnchor.MiddleCenter);

        var viewport = Rect(overview, "Cart Items", 0, -22, 246, 96);
        viewport.gameObject.AddComponent<RectMask2D>();
        cartScroll = viewport.gameObject.AddComponent<ScrollRect>();
        cartScroll.viewport = viewport;
        cartScroll.horizontal = false;
        cartScroll.movementType = ScrollRect.MovementType.Clamped;
        cartScroll.scrollSensitivity = 24f;
        cartRows = Rect(viewport, "Cart Rows", 0, 0, 246, 0);
        cartRows.anchorMin = cartRows.anchorMax = new Vector2(.5f, 1f);
        cartRows.pivot = new Vector2(.5f, 1f);
        cartScroll.content = cartRows;

        cartQuantities = new Text[catalog.Length];
        for (int i = 0; i < catalog.Length; i++)
        {
            int index = i;
            var row = Rect(cartRows, catalog[i].Name, 0, 0, 246, CartRowHeight);
            row.anchorMin = row.anchorMax = new Vector2(.5f, 1f);
            row.gameObject.AddComponent<Image>().color = Tile;
            cartQuantities[i] = Label(row, "", 64, 0, 40, CartRowHeight, 15, Color.white, TextAnchor.MiddleRight);
            FitName(Label(row, catalog[i].Name, -47, 0, 138, CartRowHeight, 15, Color.white));
            var remove = Control(row, $"Remove {catalog[i].Name}", 105, 0, 25, 22, DetailPanel, () => RemoveFromCart(index));
            Label(remove.transform, "−", 0, 0, 25, 22, 17, Muted, TextAnchor.MiddleCenter);
        }

        emptyCart = Label(overview, "Cart is empty", 0, -11, 246, 32, 16, Muted, TextAnchor.MiddleCenter);
        totalLabel = Label(overview, "", 0, -87, 246, 28, 17, Color.white);
        checkoutButton = Control(overview, "Checkout Cart", 0, -129, 246, 38, Accent, CheckoutCart);
        Label(checkoutButton.transform, "Checkout", 0, 0, 234, 38, 19, Panel, TextAnchor.MiddleCenter)
            .fontStyle = FontStyle.Bold;
    }

    // Keep the last clicked product visible even if there is not enough cash to add it.
    void Select(int index)
    {
        if (selected >= 0)
        {
            tileBackgrounds[selected].color = unlockedProducts[selected] ? Tile : LockedTile;
        }
        selected = index;
        bool hasProduct = selected >= 0;
        productSpecs.SetActive(hasProduct);
        previewBackground.SetActive(hasProduct);
        if (hasProduct)
        {
            tileBackgrounds[selected].color = unlockedProducts[selected] ? SelectedTile : SelectedLockedTile;
            var product = catalog[selected];
            SetSprite(productImage, product.Image);
            productName.text = product.Name;
            units.text = $"{product.Units} units · {Money(product.Cost)}";
        }
        else
        {
            SetSprite(productImage, null);
            productName.text = "Select a product";
        }
    }

    // The first click unlocks the product. Later clicks add cartons to the cart.
    void OnProductClick(int index)
    {
        Select(index);
        if (!unlockedProducts[index])
        {
            if (unlock(index, cartTotal))
            {
                cashWarning.enabled = false;
                lockedBadges[index].SetActive(false);
                Select(index);
            }
            return;
        }

        var product = catalog[index];
        if ((long)cartTotal + product.Cost > balance)
        {
            ShowCashWarning();
            return;
        }

        cashWarning.enabled = false;
        quantities[index]++;
        cartTotal += product.Cost;
        cartCount++;
        RefreshCart();
    }

    // Remove one carton and release that amount of the cart allowance.
    void RemoveFromCart(int index)
    {
        if (quantities[index] == 0)
        {
            return;
        }

        cashWarning.enabled = false;
        quantities[index]--;
        cartTotal -= catalog[index].Cost;
        cartCount--;
        RefreshCart();
    }

    void CheckoutCart()
    {
        if (checkoutButton.interactable && buy(quantities))
        {
            ClearCart();
        }
    }

    void ClearCart()
    {
        cashWarning.enabled = false;
        Array.Clear(quantities, 0, quantities.Length);
        cartTotal = 0;
        cartCount = 0;
        RefreshCart();
    }

    // Display only items in the cart and keep the total and checkout availability synchronized.
    void RefreshCart()
    {
        int rowsShown = 0;
        for (int i = 0; i < quantities.Length; i++)
        {
            var row = (RectTransform)cartQuantities[i].transform.parent;
            row.gameObject.SetActive(quantities[i] > 0);
            if (quantities[i] > 0)
            {
                row.anchoredPosition = new Vector2(0, -CartRowHeight * .5f - rowsShown++ * (CartRowHeight + 3));
                cartQuantities[i].text = $"×{quantities[i]}";
            }
        }
        cartRows.sizeDelta = new Vector2(246, Mathf.Max(0, rowsShown * (CartRowHeight + 3) - 3));
        emptyCart.gameObject.SetActive(cartCount == 0);
        clearButton.interactable = cartCount > 0;
        string cartonLabel = cartCount == 1 ? "carton" : "cartons";
        totalLabel.text = $"{cartCount} {cartonLabel}  ·  Total {Money(cartTotal)}";
        RefreshCheckoutButton();
    }

    public void Open(int balance, Action onClose)
    {
        close = onClose;
        Select(-1);
        ShowBalance(balance);
        canvasRoot.SetActive(true);
        catalogScroll.StopMovement();
        catalogScroll.verticalNormalizedPosition = 1f;
        cartScroll.verticalNormalizedPosition = 1f;
    }

    // Closing the ordering session discards any cartons that have not been paid for.
    public void Close()
    {
        ClearCart();
        canvasRoot.SetActive(false);
        close = null;
    }

    // Keep the cart total checked against the latest cash balance.
    public void ShowBalance(int amount)
    {
        balance = amount;
        cash.text = $"Cash  {Money(balance)}";
        RefreshCheckoutButton();
    }

    // Keep failed purchases visible in the header instead of adding a footer message.
    public void ShowCashWarning()
    {
        cashWarning.enabled = true;
    }

    void RefreshCheckoutButton()
    {
        checkoutButton.interactable = cartCount > 0 && cartTotal <= balance;
    }

    // Format integer cents for display without changing stored prices.
    internal static string Money(int cents)
    {
        string sign = cents < 0 ? "-$" : "$";
        return sign + Math.Abs(cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    }

    static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    static Image ProductImage(Transform parent, float width, float height)
    {
        var image = Rect(parent, "Product Image", 0, 0, width, height).gameObject.AddComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    static void SetSprite(Image image, Sprite sprite)
    {
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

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

    static Button Control(Transform parent, string name, float x, float y, float width, float height,
        Color background, Action action)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = background;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        return button;
    }

    // The canvas is parented to the HUD, so retire it explicitly if the terminal is removed.
    void OnDestroy()
    {
        if (canvasRoot != null)
        {
            Destroy(canvasRoot);
        }
    }
}
