using UnityEngine;

// Keep a shelf unit reserved until the customer's payment completes.
public sealed class BasketItem
{
    readonly GameObject shelfUnit;
    public GameObject Model { get; }
    public RetailPrice Price { get; }
    public int UnitCents { get; }
    public bool RequiresRefrigeration { get; }

    public BasketItem(GameObject shelfUnit, GameObject model, RetailPrice price, bool requiresRefrigeration = false)
    {
        this.shelfUnit = shelfUnit;
        Model = model;
        Price = price;
        RequiresRefrigeration = requiresRefrigeration;
        // Honor the shelf price the shopper accepted when they took this unit.
        UnitCents = price.UnitCents;
    }

    // Move the reserved stock into the world as one recoverable product.
    public void DropToFloor(Vector3 position)
    {
        if (shelfUnit == null)
        {
            return;
        }

        var dropped = Object.Instantiate(Model, position, Quaternion.identity);
        var renderers = dropped.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        var collider = dropped.AddComponent<BoxCollider>();
        collider.center = dropped.transform.InverseTransformPoint(bounds.center);
        collider.size = bounds.size;
        collider.contactOffset = .002f;
        var pickup = dropped.AddComponent<PickableBox>();
        pickup.BeginLooseStockFall(Model, Price, RequiresRefrigeration);
        Settle(true);
    }

    // Clear the shelf slot after a sale or release the reservation if the trip is abandoned.
    public void Settle(bool sold)
    {
        if (shelfUnit == null)
        {
            return;
        }
        if (sold)
        {
            Object.Destroy(shelfUnit);
        }
        else
        {
            shelfUnit.SetActive(true);
        }
    }
}
