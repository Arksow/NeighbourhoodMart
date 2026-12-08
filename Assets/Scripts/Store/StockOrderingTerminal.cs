using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Sell cartons from the catalog and dispatch orders to the outdoor drop-off.
[RequireComponent(typeof(StockOrderingMenu))]
public sealed class StockOrderingTerminal : MonoBehaviour
{
    public readonly struct Product
    {
        public readonly string Name;
        public readonly int Units;
        public readonly int Cost;
        public readonly int UnlockCost;
        public readonly Sprite Image;
        public readonly GameObject ShelfModel;
        public readonly RetailPrice Price;
        public readonly bool RequiresRefrigeration;

        public Product(string name, int units, int cost, Sprite image, GameObject shelfModel, bool requiresRefrigeration = false, int unlockCost = 1000)
        {
            Name = name;
            Units = units;
            Cost = cost;
            UnlockCost = unlockCost;
            Image = image;
            ShelfModel = shelfModel;
            RequiresRefrigeration = requiresRefrigeration;
            // Start at wholesale cost per unit and share the same editable price across all cartons.
            int unitCost = (int)Math.Round(cost / (decimal)units, MidpointRounding.AwayFromZero);
            Price = new RetailPrice(name, units, unitCost, unitCost, image);
        }
    }

    // Keep catalog entries editable in the Inspector and create one shared retail price for each.
    [Serializable]
    struct CatalogEntry
    {
        public string Name;
        [Min(1)] public int Units;
        [Min(1)] public int Cost;
        public bool StartsUnlocked;
        public Sprite Image;
        public GameObject ShelfModel;
        public bool RequiresRefrigeration;
    }

    [SerializeField, Min(0)] int startingCash = 15000;
    [SerializeField, Min(1), Tooltip("One-time fee for the first locked product, in cents.")]
    int productUnlockCost = 1000;
    [SerializeField, Min(1), Tooltip("Increase in the unlock fee for each successive locked product, in cents.")]
    int productUnlockCostStep = 100;
    [SerializeField] Text cashHud;
    [SerializeField] PickableBox cartonPrefab;
    [SerializeField] Transform deliverySpot;
    [SerializeField, Min(.1f)] float deliveryDropHeight = 1.8f;
    [SerializeField] CatalogEntry[] products;

    readonly Queue<Product> pendingOrders = new Queue<Product>();
    Product[] catalog;
    bool[] unlockedProducts;
    StockOrderingMenu menu;
    Rigidbody arrivingCarton;
    int balance;
    int deliveredCount;
    float nextDeliveryCheck;
    Vector3 cartonHalfSize;
    Vector3 cartonCenterOffset;
    Vector3 cartonVerticalExtents;
    Quaternion cartonRotation;
    float cartonHalfHeight;

    bool CanDispatch => arrivingCarton == null || arrivingCarton.isKinematic || arrivingCarton.IsSleeping();

    // Build the catalog and cache the carton dimensions used for delivery checks.
    void Awake()
    {
        catalog = new Product[products.Length];
        unlockedProducts = new bool[products.Length];
        int nextUnlockCost = productUnlockCost;
        // Only locked products advance the fee so starter products can be ordered immediately.
        for (int index = 0; index < products.Length; index++)
        {
            CatalogEntry entry = products[index];
            unlockedProducts[index] = entry.StartsUnlocked;
            catalog[index] = new Product(entry.Name, entry.Units, entry.Cost, entry.Image, entry.ShelfModel,
                entry.RequiresRefrigeration, entry.StartsUnlocked ? 0 : nextUnlockCost);
            if (!entry.StartsUnlocked)
            {
                nextUnlockCost += productUnlockCostStep;
            }
        }
        var collider = cartonPrefab.GetComponent<BoxCollider>();
        Vector3 scale = cartonPrefab.transform.localScale;
        cartonHalfSize = Vector3.Scale(collider.size, scale) * .5f;
        cartonRotation = cartonPrefab.transform.rotation;
        cartonCenterOffset = cartonRotation * Vector3.Scale(collider.center, scale);
        Vector3 localUp = Quaternion.Inverse(cartonRotation) * Vector3.up;
        cartonVerticalExtents = new Vector3(Mathf.Abs(localUp.x), Mathf.Abs(localUp.y), Mathf.Abs(localUp.z));
        cartonHalfHeight = Vector3.Dot(cartonHalfSize, cartonVerticalExtents);

        balance = startingCash;
        UpdateCashHud();
        menu = GetComponent<StockOrderingMenu>();
        menu.Initialize(catalog, unlockedProducts, Unlock, Buy);
    }

    // Dispatch queued orders once the previous carton settles and the path clears.
    void Update()
    {
        if (pendingOrders.Count == 0 || !CanDispatch || Time.time < nextDeliveryCheck)
        {
            return;
        }

        nextDeliveryCheck = Time.time + .25f;
        if (TryFindDropPosition(out Vector3 position))
        {
            Dispatch(pendingOrders.Dequeue(), position);
        }
    }

    // Pick shopping requests from the products made available in this run.
    public Product[] ChooseShoppingList()
    {
        var choices = new List<Product>(catalog.Length);
        for (int i = 0; i < catalog.Length; i++)
        {
            if (unlockedProducts[i])
            {
                choices.Add(catalog[i]);
            }
        }
        if (choices.Count == 0)
        {
            return Array.Empty<Product>();
        }

        int count = UnityEngine.Random.Range(1, Mathf.Min(3, choices.Count) + 1);
        var list = new Product[count];
        for (int i = 0; i < count; i++)
        {
            int index = UnityEngine.Random.Range(i, choices.Count);
            (choices[i], choices[index]) = (choices[index], choices[i]);
            list[i] = choices[i];
        }
        return list;
    }

    // Checkout credits this same balance, which also funds stock orders.
    public const int BankruptcyBalance = -100_000;
    public int CashBalance => balance;
    public int CheckoutIncome { get; private set; }
    public int StockCosts { get; private set; }
    public int UnlockCosts { get; private set; }

    public void RecordSale(int cents)
    {
        CheckoutIncome += cents;
        balance += cents;
        UpdateCashHud();
    }

    // Deduct the weekly rent from the same balance used for sales and stock purchases.
    public void PayRent(int cents)
    {
        balance -= cents;
        UpdateCashHud();
    }

    // Show the catalog with the current store balance.
    public void Open(Action onClose)
    {
        menu.Open(balance, onClose);
    }

    // Close the ordering menu.
    public void Close()
    {
        menu.Close();
    }

    // Charge a product's unlock fee once without spending money reserved by the cart.
    bool Unlock(int index, int cartTotal)
    {
        if (unlockedProducts[index])
        {
            return false;
        }
        int unlockCost = catalog[index].UnlockCost;
        if ((long)cartTotal + unlockCost > balance)
        {
            menu.ShowBalance(balance);
            menu.ShowCashWarning();
            return false;
        }

        unlockedProducts[index] = true;
        UnlockCosts += unlockCost;
        balance -= unlockCost;
        UpdateCashHud();
        menu.ShowBalance(balance);
        return true;
    }

    // Validate the whole cart before dispatching anything or charging the store.
    bool Buy(int[] quantities)
    {
        if (quantities.Length != catalog.Length)
        {
            return false;
        }

        long total = 0;
        for (int i = 0; i < catalog.Length; i++)
        {
            int quantity = quantities[i];
            if (quantity < 0 || (quantity > 0 && !unlockedProducts[i]))
            {
                return false;
            }
            total += (long)catalog[i].Cost * quantity;
        }

        if (total <= 0)
        {
            return false;
        }

        if (total > balance)
        {
            menu.ShowBalance(balance);
            menu.ShowCashWarning();
            return false;
        }

        bool dispatchNow = pendingOrders.Count == 0 && CanDispatch;
        Vector3 drop = default;
        if (dispatchNow && !TryFindDropPosition(out drop))
        {
            return false;
        }

        // Use the existing outdoor delivery queue for every carton after the first.
        for (int i = 0; i < catalog.Length; i++)
        {
            for (int count = 0; count < quantities[i]; count++)
            {
                if (dispatchNow)
                {
                    Dispatch(catalog[i], drop);
                    dispatchNow = false;
                }
                else
                {
                    pendingOrders.Enqueue(catalog[i]);
                }
            }
        }
        StockCosts += (int)total;
        balance -= (int)total;
        UpdateCashHud();
        menu.ShowBalance(balance);
        return true;
    }

    // Keep the HUD in sync with the same balance used by the ordering menu.
    void UpdateCashHud()
    {
        if (cashHud != null)
        {
            cashHud.text = $"Cash  {StockOrderingMenu.Money(balance)}";
        }
    }

    // Find a clear fall path from above the carton stack.
    bool TryFindDropPosition(out Vector3 position)
    {
        // Each delivery uses the same horizontal position. Find the top of the existing stack.
        float landingY = deliverySpot.position.y;
        float scanHeight = deliveryDropHeight + deliveredCount * (2f * cartonHalfSize.magnitude);
        Physics.SyncTransforms();
        foreach (RaycastHit hit in Physics.RaycastAll(deliverySpot.position + Vector3.up * scanHeight, Vector3.down,
            scanHeight, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.TryGetComponent(out PickableBox carton) && !carton.IsLooseStock && carton.Units > 0)
            {
                landingY = Mathf.Max(landingY, hit.collider.bounds.max.y);
            }
        }

        var landingCenter = new Vector3(deliverySpot.position.x, landingY + cartonHalfHeight + .015f, deliverySpot.position.z);
        Vector3 drop = Vector3.up * deliveryDropHeight;
        position = landingCenter + drop - cartonCenterOffset;
        return !Physics.CheckBox(landingCenter + drop * .5f, cartonHalfSize + cartonVerticalExtents * (deliveryDropHeight * .5f),
            cartonRotation, ~0, QueryTriggerInteraction.Ignore);
    }

    // Spawn the carton with its product data, picture and shelf model.
    void Dispatch(Product product, Vector3 position)
    {
        PickableBox carton = Instantiate(cartonPrefab, position, cartonRotation);
        carton.BeginDeliveryFall(product.Name, product.Units, product.Image, product.ShelfModel, product.Price, product.RequiresRefrigeration);
        arrivingCarton = carton.GetComponent<Rigidbody>();
        deliveredCount++;
    }
}
