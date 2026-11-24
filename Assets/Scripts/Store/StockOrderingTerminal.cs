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
        public readonly Sprite Image;
        public readonly GameObject ShelfModel;
        public readonly RetailPrice Price;

        public Product(string name, int units, int cost, Sprite image, GameObject shelfModel)
        {
            Name = name;
            Units = units;
            Cost = cost;
            Image = image;
            ShelfModel = shelfModel;
            // Start retail prices at approximately 50% above the wholesale cost per unit.
            Price = new RetailPrice(name, units, Mathf.RoundToInt(1.5f * cost / units));
        }
    }

    [SerializeField, Min(0)] int startingCash = 15000;
    [SerializeField] Text cashHud;
    [SerializeField] PickableBox cartonPrefab;
    [SerializeField] Transform deliverySpot;
    [SerializeField, Min(.1f)] float deliveryDropHeight = 1.8f;
    [SerializeField] Sprite cannedFoodImage;
    [SerializeField] Sprite softDrinksImage;
    [SerializeField] Sprite cerealImage;
    [SerializeField] Sprite snackPacksImage;
    [SerializeField] GameObject cannedFoodModel;
    [SerializeField] GameObject softDrinksModel;
    [SerializeField] GameObject cerealModel;
    [SerializeField] GameObject snackPacksModel;

    readonly Queue<Product> pendingOrders = new Queue<Product>();
    Product[] catalog;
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
        catalog = new[]
        {
            new Product("Canned food", 12, 1800, cannedFoodImage, cannedFoodModel),
            new Product("Soft drinks", 12, 2400, softDrinksImage, softDrinksModel),
            new Product("Cereal", 8, 2600, cerealImage, cerealModel),
            new Product("Snack packs", 16, 3200, snackPacksImage, snackPacksModel)
        };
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
        menu.Initialize(catalog, Buy);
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

    // Pick one to three distinct products for a customer's trip.
    public Product[] ChooseShoppingList()
    {
        var choices = (Product[])catalog.Clone();
        int count = UnityEngine.Random.Range(1, Mathf.Min(3, choices.Length) + 1);
        var list = new Product[count];
        for (int i = 0; i < count; i++)
        {
            int index = UnityEngine.Random.Range(i, choices.Length);
            (choices[i], choices[index]) = (choices[index], choices[i]);
            list[i] = choices[i];
        }
        return list;
    }

    // Checkout credits this same balance, which also funds stock orders.
    public int CashBalance => balance;

    public void RecordSale(int cents)
    {
        balance += cents;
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

    // Check funds, send or queue the order, and charge once the order is accepted.
    void Buy(int productIndex)
    {
        Product product = catalog[productIndex];
        if (balance < product.Cost)
        {
            menu.ShowBalance(balance, "Insufficient store cash.");
            return;
        }

        if (pendingOrders.Count == 0 && CanDispatch)
        {
            if (!TryFindDropPosition(out Vector3 position))
            {
                menu.ShowBalance(balance, "The outdoor delivery path is blocked.");
                return;
            }
            Dispatch(product, position);
        }
        else
        {
            pendingOrders.Enqueue(product);
        }

        balance -= product.Cost;
        UpdateCashHud();
        menu.ShowBalance(balance, $"Ordered: {product.Name} ×{product.Units}. Look outside to the right of the entrance.");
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
            if (hit.collider.TryGetComponent(out PickableBox carton) && carton.Units > 0)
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
        carton.BeginDeliveryFall(product.Name, product.Units, product.Image, product.ShelfModel, product.Price);
        arrivingCarton = carton.GetComponent<Rigidbody>();
        deliveredCount++;
    }
}
