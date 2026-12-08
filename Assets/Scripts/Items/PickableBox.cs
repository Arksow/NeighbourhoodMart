using UnityEngine;

// Handles pickup and drop physics for cartons and individual recovered products.
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class PickableBox : MonoBehaviour
{
    Rigidbody body;
    BoxCollider boxCollider;
    BoxAnimation boxAnimation;
    StockCartonLabel stockLabel;
    Vector3 worldScale;
    RigidbodyInterpolation restingInterpolation;
    RigidbodyConstraints restingConstraints;
    Transform carryAnchor;
    bool startsAtRest = true;
    public bool IsHeld
    {
        get;
        private set;
    }

    // Stock delivered by the terminal is available to the shelves and the carry HUD.
    public string Contents { get; private set; }
    public int Units { get; private set; }
    public Sprite ProductImage { get; private set; }
    public GameObject ShelfModel { get; private set; }
    public RetailPrice SellingPrice { get; private set; }
    public bool RequiresRefrigeration { get; private set; }
    public bool IsLooseStock { get; private set; }
    public Quaternion CarryRotation => IsLooseStock ? Quaternion.identity : Quaternion.Euler(-90f, 0f, 0f);

    // Configure a single item dropped at checkout to use the regular stocking interaction.
    public void BeginLooseStockFall(GameObject model, RetailPrice sellingPrice, bool requiresRefrigeration)
    {
        IsLooseStock = true;
        Contents = sellingPrice.ProductName;
        Units = 1;
        ProductImage = sellingPrice.ProductImage;
        ShelfModel = model;
        SellingPrice = sellingPrice;
        RequiresRefrigeration = requiresRefrigeration;
        startsAtRest = false;
        body.mass = .15f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.WakeUp();
        UpdateStockName();
    }

    // Set the delivered product and steady the carton horizontally while gravity lowers it.
    public void BeginDeliveryFall(string contents, int units, Sprite productImage, GameObject shelfModel, RetailPrice sellingPrice, bool requiresRefrigeration = false)
    {
        Contents = contents;
        Units = units;
        ProductImage = productImage;
        ShelfModel = shelfModel;
        SellingPrice = sellingPrice;
        RequiresRefrigeration = requiresRefrigeration;
        UpdateStockName();
        if (productImage != null)
        {
            stockLabel = StockCartonLabel.Attach(boxCollider, contents, units, productImage);
        }
        startsAtRest = false;
        // Keep uncollected deliveries in a stack while their vertical motion uses gravity.
        body.constraints = restingConstraints | RigidbodyConstraints.FreezePositionX
            | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        body.WakeUp();
    }

    // Subtract one stocked item and refresh the name and printed quantities.
    public void RemoveUnit()
    {
        if (Units <= 0)
        {
            return;
        }

        Units--;
        UpdateStockName();
        stockLabel?.UpdateAmount(Units);
    }

    // Keep the carton name in the hierarchy consistent with its contents.
    void UpdateStockName()
    {
        gameObject.name = IsLooseStock ? $"Dropped {Contents}" : $"{Contents} ×{Units} Carton";
    }

    // Mount the carried carton on a rack surface and close its flaps.
    public void StoreOn(Transform bay)
    {
        Quaternion rotation = bay.rotation * Quaternion.Euler(-90f, 0f, 0f);
        Vector3 scaledCenter = Vector3.Scale(boxCollider.center, worldScale);
        float halfHeight = boxCollider.size.z * worldScale.z * .5f;
        Vector3 position = bay.position + Vector3.up * (halfHeight + .003f) - rotation * scaledCenter;

        transform.SetParent(bay, true);
        transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
        carryAnchor = null;
        IsHeld = false;
        boxCollider.enabled = true;
        boxAnimation?.Close();
    }

    // Cache once and let the tightly packed display start at rest.
    void Awake()
    {
        body = GetComponent<Rigidbody>();
        boxCollider = GetComponent<BoxCollider>();
        boxAnimation = GetComponent<BoxAnimation>();
        worldScale = transform.lossyScale;
        restingInterpolation = body.interpolation;
        restingConstraints = body.constraints;
    }

    // Keep existing placed cartons at rest and allow new deliveries to fall.
    void Start()
    {
        if (startsAtRest && !IsHeld)
        {
            body.Sleep();
        }
    }

    // Parenting to a camera anchor keeps the open carton below the aiming dot.
    public void PickUp(Transform anchor)
    {
        if (IsHeld)
        {
            return;
        }
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        // Physics interpolation must not replay an old world pose while the camera moves.
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
        body.constraints = restingConstraints;
        carryAnchor = anchor;
        boxCollider.enabled = false;
        IsHeld = true;
        transform.SetParent(anchor, true);
        transform.localPosition = Vector3.zero;
        transform.localRotation = CarryRotation;
        FollowAnchor();
        boxAnimation?.Open();
    }

    // Update the physics pose as well as the Transform after the camera moves.
    public void FollowAnchor()
    {
        if (!IsHeld || carryAnchor == null)
        {
            return;
        }
        Quaternion rotation = carryAnchor.rotation * CarryRotation;
        transform.SetPositionAndRotation(carryAnchor.position, rotation);
        body.position = carryAnchor.position;
        body.rotation = rotation;
    }

    // Reject occupied drop positions, including shelves, walls and other cartons.
    public bool CanDrop(Vector3 position, Quaternion rotation, Transform player)
    {
        Vector3 center = position + rotation * Vector3.Scale(boxCollider.center, worldScale);
        Vector3 halfSize = Vector3.Scale(boxCollider.size, worldScale) * .5f;
        foreach (Collider obstacle in Physics.OverlapBox(center, halfSize + Vector3.one * .002f, rotation, ~0, QueryTriggerInteraction.Ignore))
        {
            if (obstacle != boxCollider && !obstacle.transform.IsChildOf(player))
            {
                return false;
            }
        }
        return true;
    }

    // Detach before enabling physics so the player cannot drag a dropped box.
    public void Drop(Vector3 position, Quaternion rotation)
    {
        transform.SetParent(null, true);
        transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
        carryAnchor = null;
        IsHeld = false;
        boxCollider.enabled = true;
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.interpolation = restingInterpolation;
        body.WakeUp();
        boxAnimation?.Close();
    }
}
