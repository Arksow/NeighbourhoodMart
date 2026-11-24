using UnityEngine;

// Keep a shelf unit reserved until the customer's payment completes.
public sealed class BasketItem
{
    readonly GameObject shelfUnit;
    public GameObject Model { get; }
    public RetailPrice Price { get; }

    public BasketItem(GameObject shelfUnit, GameObject model, RetailPrice price)
    {
        this.shelfUnit = shelfUnit;
        Model = model;
        Price = price;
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
