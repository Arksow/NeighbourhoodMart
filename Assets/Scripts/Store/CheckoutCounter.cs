using System.Collections.Generic;
using UnityEngine;

// Queue shoppers, scan their basket and complete a sale through card or cash.
public sealed class CheckoutCounter : MonoBehaviour
{
    enum Stage { Idle, Scanning, Card, Cash, MakingChange }

    const int CorrectCheckoutRatingTenths = 1;
    internal static readonly int[] CashDenominations = { 200, 500, 1000, 2000, 5000, 10000 };
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] Transform[] queuePoints;
    [SerializeField] Transform itemOrigin;
    [SerializeField] Transform paymentPoint;
    [SerializeField] Transform cashierStand;
    [SerializeField] CheckoutHud hud;
    [SerializeField] CashDrawer drawer;
    [SerializeField] StockOrderingTerminal economy;
    [SerializeField] ShopRating rating;
    [SerializeField] Material cardMaterial;
    [SerializeField] Material cashMaterial;
    [SerializeField] Texture2D cardArtwork;
    [SerializeField] Texture2D[] banknoteArtwork;
    [SerializeField, Range(0f, 1f)] float cardChance = .5f;

    readonly List<CustomerRoute> queue = new List<CustomerRoute>();
    readonly List<GameObject> props = new List<GameObject>();
    readonly Stack<int> selectedChange = new Stack<int>();
    CustomerRoute serving;
    Stage stage;
    int scanned;
    int total;
    int tender;
    int changeTotal;

    public int CompletedCheckouts { get; private set; }
    public Vector3 CounterPosition => itemOrigin.position;
    public Transform CashierStand => cashierStand;

    // A shopper becomes exempt from the queue timeout after their first successful scan.
    public bool HasStartedScanning(CustomerRoute customer) => serving == customer && scanned > 0;

    // Reserve a position for each shopper, up to the number of usable queue markers.
    public bool Join(CustomerRoute customer)
    {
        if (queue.Count >= queuePoints.Length)
        {
            return false;
        }
        queue.Add(customer);
        return true;
    }

    public bool TryGetQueuePosition(CustomerRoute customer, out int index, out Vector3 point)
    {
        index = queue.IndexOf(customer);
        point = index >= 0 ? queuePoints[index].position : default;
        return index >= 0;
    }

    // If the customer abandons the order, clear their checkout props and advance the line.
    public void Remove(CustomerRoute customer)
    {
        queue.Remove(customer);
        if (serving == customer)
        {
            serving = null;
            ClearCounter();
            if (hud != null)
            {
                hud.ResetCheckout();
            }
        }
    }

    // Set out the basket for the first customer once they reach the register.
    void Update()
    {
        if (serving != null || queue.Count == 0 || !queue[0].ReadyForCheckout)
        {
            return;
        }

        serving = queue[0];
        stage = Stage.Scanning;
        for (int i = 0; i < serving.Basket.Count; i++)
        {
            SetOutItem(serving.Basket[i], i);
        }
        Physics.SyncTransforms();
        ShowScanCount();
    }

    // Create a physical copy of each reserved unit on the counter.
    void SetOutItem(BasketItem basketItem, int index)
    {
        Vector3 position = itemOrigin.position + new Vector3(index % 3 * .235f, 0f, index / 3 * .19f);
        var item = Instantiate(basketItem.Model, position, itemOrigin.rotation * basketItem.Model.transform.rotation, transform);
        // Some packages have separate geometry for the lid, bottle or wrapping.
        var renderers = item.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        for (int mesh = 1; mesh < renderers.Length; mesh++)
        {
            bounds.Encapsulate(renderers[mesh].bounds);
        }
        var clickCollider = item.AddComponent<BoxCollider>();
        clickCollider.center = item.transform.InverseTransformPoint(bounds.center);
        clickCollider.size = LocalBoundsSize(item.transform, bounds.size);
        var target = item.AddComponent<CheckoutTarget>();
        target.Configure($"Left click: scan {basketItem.Price.ProductName}", () => Scan(basketItem, item));
        props.Add(item);
    }

    // Translate world-aligned mesh bounds into the model's imported local axes.
    static Vector3 LocalBoundsSize(Transform model, Vector3 size)
    {
        var x = model.InverseTransformVector(Vector3.right * size.x);
        var y = model.InverseTransformVector(Vector3.up * size.y);
        var z = model.InverseTransformVector(Vector3.forward * size.z);
        return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
            Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
            Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
    }

    // Remove each scanned copy and reveal the payment method only after the basket is scanned.
    void Scan(BasketItem item, GameObject counterProp)
    {
        if (stage != Stage.Scanning || !props.Remove(counterProp))
        {
            return;
        }

        counterProp.SetActive(false);
        Destroy(counterProp);
        scanned++;
        total += item.UnitCents;
        if (scanned == serving.Basket.Count)
        {
            BeginPayment();
        }
        else
        {
            ShowScanCount();
        }
    }

    void ShowScanCount()
    {
        hud.Show("Checkout", $"Scan items  {scanned}/{serving.Basket.Count}   ·   Total {Money(total)}");
    }

    // Display a card or cash on the counter for the cashier to click.
    void BeginPayment()
    {
        bool card = Random.value < cardChance;
        stage = card ? Stage.Card : Stage.Cash;
        tender = card ? total : CashTender(total);
        var payment = GameObject.CreatePrimitive(PrimitiveType.Cube);
        payment.name = card ? "Customer Payment Card" : "Customer Cash";
        payment.transform.SetParent(transform, false);
        Vector3 size = card ? new Vector3(.148f, .0038f, .0925f) : new Vector3(.18f, .003f, .09f);
        payment.transform.localScale = size;
        // The marker sits on the countertop, so lift the prop center by half its thickness.
        payment.transform.SetPositionAndRotation(paymentPoint.position + paymentPoint.up * (size.y * .5f), paymentPoint.rotation);
        Material material = card ? cardMaterial : cashMaterial;
        payment.GetComponent<Renderer>().sharedMaterial = material;
        ShowPaymentFace(payment.transform, material, card ? cardArtwork : CashArtwork());
        // Keep the thin paper and plastic easy to target from the cashier's standing position.
        payment.GetComponent<BoxCollider>().size = new Vector3(1.5f, .09f / payment.transform.localScale.y, 1.7f);
        props.Add(payment);
        Physics.SyncTransforms();
        var target = payment.AddComponent<CheckoutTarget>();
        if (card)
        {
            target.Configure("Left click: take card payment", TakeCard);
            hud.Show("Card payment", $"Total {Money(total)}   ·   Click the customer's card.");
        }
        else
        {
            target.Configure("Left click: accept cash and open drawer", () => AcceptCash(payment));
            hud.Show("Cash payment", $"Total {Money(total)}   ·   Received {Money(tender)}");
        }
    }

    // Print artwork on the upper face while the prop body carries the existing click collider.
    static void ShowPaymentFace(Transform payment, Material material, Texture2D artwork)
    {
        if (artwork == null)
        {
            return;
        }

        var print = new GameObject("Payment Artwork", typeof(MeshFilter), typeof(MeshRenderer));
        print.transform.SetParent(payment, false);
        print.transform.localPosition = Vector3.up * .54f;
        print.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        print.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var renderer = print.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        var properties = new MaterialPropertyBlock();
        properties.SetTexture(BaseMap, artwork);
        properties.SetColor(BaseColor, Color.white);
        renderer.SetPropertyBlock(properties);
    }

    // A multi-note payment shows the highest visible denomination on top.
    Texture2D CashArtwork()
    {
        int topNote = Mathf.Min(tender, CashDenominations[CashDenominations.Length - 1]);
        int index = System.Array.IndexOf(CashDenominations, topNote);
        return index >= 0 && banknoteArtwork != null && index < banknoteArtwork.Length ? banknoteArtwork[index] : null;
    }

    static int CashTender(int total)
    {
        foreach (int bill in CashDenominations)
        {
            if (bill >= total)
            {
                return bill;
            }
        }
        return ((total + 4999) / 5000) * 5000;
    }

    void TakeCard()
    {
        if (stage == Stage.Card)
        {
            CompleteSale(total, CorrectCheckoutRatingTenths, "Card approved");
        }
    }

    // Accept the customer's bill and let the player pick change from the physical tray.
    void AcceptCash(GameObject payment)
    {
        if (stage != Stage.Cash)
        {
            return;
        }

        stage = Stage.MakingChange;
        props.Remove(payment);
        payment.SetActive(false);
        Destroy(payment);
        drawer.Open(TakeChange, UndoChange, ClearChange, GiveChange);
        ShowChange();
    }

    // Keep the money in the till until the selected change is handed back.
    long AvailableCash => (long)Mathf.Max(0, economy.CashBalance) + tender;

    void TakeChange(int cents)
    {
        if (stage != Stage.MakingChange)
        {
            return;
        }
        if ((long)changeTotal + cents > AvailableCash)
        {
            ShowChange("Not enough cash in the till");
            return;
        }

        selectedChange.Push(cents);
        changeTotal += cents;
        ShowChange();
    }

    void UndoChange()
    {
        if (selectedChange.TryPop(out int cents))
        {
            changeTotal -= cents;
            ShowChange();
        }
    }

    void ClearChange()
    {
        selectedChange.Clear();
        changeTotal = 0;
        ShowChange();
    }

    void ShowChange(string title = "Cash drawer")
    {
        hud.Show(title, $"Total {Money(total)}   ·   Paid {Money(tender)}\nChange selected {Money(changeTotal)}");
    }

    // Settle the amount actually handed back and keep the existing customer reactions.
    void GiveChange()
    {
        if (stage != Stage.MakingChange)
        {
            return;
        }
        if (changeTotal > AvailableCash)
        {
            ShowChange("Not enough cash in the till");
            return;
        }

        int expected = tender - total;
        int ratingChange = changeTotal == expected ? CorrectCheckoutRatingTenths : changeTotal < expected ? -5 : 0;
        string result = changeTotal == expected ? "Correct change" :
            changeTotal < expected ? "Customer received too little change" : "Extra change given";
        CompleteSale(tender - changeTotal, ratingChange, result);
    }

    // Settle cash, stock and rating once before letting the customer leave.
    void CompleteSale(int amount, int ratingChange, string result)
    {
        var customer = serving;
        serving = null;
        queue.Remove(customer);
        ClearCounter();
        economy.RecordSale(amount);
        CompletedCheckouts++;
        // A partial shopping list can still be paid for, but it earns no positive rating.
        if (ratingChange < 0 || (ratingChange > 0 && !customer.MissedRequestedProduct))
        {
            rating.AdjustTenths(ratingChange);
        }
        customer.CompleteCheckout(ratingChange < 0);
        hud.ShowReceipt(result, $"Till change {Money(amount)}");
    }

    void ClearCounter()
    {
        foreach (var prop in props)
        {
            if (prop != null)
            {
                prop.SetActive(false);
                Destroy(prop);
            }
        }
        props.Clear();
        drawer.Close();
        selectedChange.Clear();
        changeTotal = 0;
        scanned = 0;
        total = 0;
        tender = 0;
        stage = Stage.Idle;
    }

    static string Money(int cents) => StockOrderingMenu.Money(cents);
}
