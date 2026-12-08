using UnityEngine;

// Place products from cartons on the horizontal shelf row the player aims at.
public sealed class SalesShelf : MonoBehaviour
{
    // Fit four product positions back from each original facing, all on the same shelf board.
    const int PositionsPerFacing = 4;
    const float DepthSpacing = .095f;

    struct Row
    {
        public GameObject Model;
        public string Name;
        public RetailPrice Price;
        public bool RequiresRefrigeration;
        public ShelfPriceTag Tag;
        public GameObject[] Units;
    }

    [SerializeField] Transform[] tiers;
    [SerializeField] bool refrigerated;
    [SerializeField] float priceTagSideOffset;
    Row[] rows;
    CustomerRoute browsingCustomer;

    // Each board has its own product, price tag and stock positions behind the facings.
    void Awake()
    {
        rows = new Row[tiers.Length];
        for (int index = 0; index < tiers.Length; index++)
        {
            Transform tier = tiers[index];
            int facingCount = tier.childCount;
            GameObject[] units = new GameObject[facingCount * PositionsPerFacing];
            for (int facing = 0; facing < facingCount; facing++)
            {
                Transform marker = tier.GetChild(facing);
                if (marker.childCount > 0)
                {
                    // The original spot is the second position from the front.
                    units[facingCount + facing] = marker.GetChild(0).gameObject;
                }
            }
            rows[index].Units = units;
        }
    }

    public Vector3 CustomerApproach => transform.position + tiers[0].forward * .98f;
    public bool HasStock => FindAvailableUnit(null, out _) != null;

    public bool Stocks(GameObject product)
    {
        return product != null && FindAvailableUnit(product, out _) != null;
    }

    // Reserve this fixture while one shopper walks over to it and browses.
    public bool IsOccupied => browsingCustomer != null;

    public bool TryReserve(CustomerRoute customer)
    {
        if (customer == null || IsOccupied)
        {
            return false;
        }
        browsingCustomer = customer;
        return true;
    }

    public void Release(CustomerRoute customer)
    {
        if (browsingCustomer == customer)
        {
            browsingCustomer = null;
        }
    }

    // Use the height of the aim to select a whole row, including its occupied spots.
    public string StockOne(PickableBox carton, Vector3 point)
    {
        // Chilled stock can only be placed on refrigerated displays.
        if (carton.RequiresRefrigeration && !refrigerated)
        {
            return "";
        }

        if (carton.Units == 0 || carton.ShelfModel == null)
        {
            return "This carton has no products to stock.";
        }

        int index = AimedRow(point.y);
        Transform tier = tiers[index];
        ref Row row = ref rows[index];
        GameObject model = carton.ShelfModel;
        int freeSpot = -1;
        bool hasUnits = false;
        for (int spot = 0; spot < row.Units.Length; spot++)
        {
            // A hidden unit is reserved by a shopper and still occupies its spot.
            if (row.Units[spot] != null)
            {
                hasUnits = true;
            }
            else if (freeSpot < 0)
            {
                freeSpot = spot;
            }
        }
        if (hasUnits && row.Model != null && row.Model != model)
        {
            return $"This row is for {row.Name}. Aim at another row.";
        }
        if (freeSpot < 0)
        {
            return "This row is full. Aim at another row.";
        }

        // Fill open spots across the board first, then work toward the back.
        int facingCount = tier.childCount;
        Transform facingMarker = tier.GetChild(freeSpot % facingCount);
        int depth = freeSpot / facingCount;
        Vector3 position = facingMarker.position + tier.forward * ((1 - depth) * DepthSpacing);
        // Stock prefabs face local -Z. Point that face straight out toward the aisle.
        Quaternion aisleFacing = Quaternion.LookRotation(-tier.forward, Vector3.up);
        GameObject item = Instantiate(model, position, aisleFacing);
        item.transform.SetParent(facingMarker, true);
        row.Units[freeSpot] = item;
        if (row.Model != model)
        {
            if (row.Tag != null)
            {
                row.Tag.gameObject.SetActive(false);
                Destroy(row.Tag.gameObject);
            }
            row.Model = model;
            row.Name = carton.Contents;
            row.Price = carton.SellingPrice;
            row.RequiresRefrigeration = carton.RequiresRefrigeration;
            row.Tag = row.Price == null ? null : AddPriceTag(tier, row.Price);
        }
        carton.RemoveUnit();
        return carton.Units == 0 && !carton.IsLooseStock ? "Last unit stocked." : "";
    }

    // Each row starts at its shelf board and extends up to the next one.
    int AimedRow(float height)
    {
        int row = 0;
        for (int index = 1; index < tiers.Length; index++)
        {
            if (tiers[index].position.y <= height + .008f)
            {
                row = index;
            }
        }
        return row;
    }

    // Shoppers search the rows for the requested product and reserve only an available unit.
    public BasketItem TakeUnit(GameObject product)
    {
        if (product == null)
        {
            return null;
        }

        GameObject item = FindAvailableUnit(product, out int index);
        if (item == null)
        {
            return null;
        }
        item.SetActive(false);
        return new BasketItem(item, product, rows[index].Price, rows[index].RequiresRefrigeration);
    }

    GameObject FindAvailableUnit(GameObject product, out int rowIndex)
    {
        for (rowIndex = 0; rowIndex < rows.Length; rowIndex++)
        {
            Row row = rows[rowIndex];
            if (product != null && (row.Model != product || row.Price == null))
            {
                continue;
            }
            foreach (GameObject unit in row.Units)
            {
                if (unit != null && unit.activeSelf)
                {
                    return unit;
                }
            }
        }
        return null;
    }

    // Mount tags on the front shelf rail, behind the glass on refrigerated units.
    ShelfPriceTag AddPriceTag(Transform tier, RetailPrice price)
    {
        Bounds bounds = GetComponent<BoxCollider>().bounds;
        Vector3 front = tier.forward;
        Vector3 position = tier.position;
        float depth = Mathf.Abs(front.x) * bounds.extents.x + Mathf.Abs(front.z) * bounds.extents.z;
        position += front * (depth + .012f - Vector3.Dot(position - bounds.center, front));
        position += tier.right * priceTagSideOffset;
        position.y -= refrigerated ? .031f : .045f;
        return ShelfPriceTag.Place(transform, position, tier.rotation, price);
    }
}
