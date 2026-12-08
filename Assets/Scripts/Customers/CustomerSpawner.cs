using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Spawn pedestrians at both ends of the sidewalk and give some a shopping trip.
public sealed class CustomerSpawner : MonoBehaviour
{
    [SerializeField] CustomerRoute[] customerPrefabs;
    [SerializeField] Transform westEnd;
    [SerializeField] Transform eastEnd;
    [SerializeField] Transform farWestEnd;
    [SerializeField] Transform farEastEnd;
    [SerializeField] PedestrianCrossing crossing;
    [SerializeField, Range(0f, 1f)] float passersCrossChance = .35f;
    [SerializeField] Transform storefront;
    [SerializeField] Transform entrance;
    [SerializeField] StockOrderingTerminal catalog;
    [SerializeField] CheckoutCounter checkout;
    [SerializeField] StoreDayFlow storeDay;
    [SerializeField, Range(0f, 1f)] float shopVisitChance = .3f;
    [SerializeField, Min(1)] int maxCustomers = 8;
    [SerializeField, Min(.1f)] float minSpawnDelay = 2.5f;
    [SerializeField, Min(.1f)] float maxSpawnDelay = 5f;

    readonly List<CustomerRoute> customers = new List<CustomerRoute>();
    SalesShelf[] shelves;
    float nextSpawn;

    // Starting with a short delay allows the scene and its navigation surface to load first.
    void Start()
    {
        shelves = FindObjectsByType<SalesShelf>(FindObjectsSortMode.None);
        nextSpawn = Time.time + 1f;
    }

    // Maintain a varied stream of pedestrians without crowding the sidewalk.
    void Update()
    {
        if (Time.time < nextSpawn)
        {
            return;
        }

        nextSpawn = Time.time + Random.Range(minSpawnDelay, Mathf.Max(minSpawnDelay, maxSpawnDelay));
        customers.RemoveAll(customer => customer == null);
        if (customers.Count < maxCustomers)
        {
            SpawnCustomer();
        }
    }

    // Choose the route direction, character model and whether this pedestrian wants to shop.
    void SpawnCustomer()
    {
        bool eastbound = Random.value < .5f;
        bool farSide = crossing != null && Random.value < .5f;
        Transform west = farSide ? farWestEnd : westEnd;
        Transform east = farSide ? farEastEnd : eastEnd;
        Transform start = eastbound ? west : east;
        Transform finish = eastbound ? east : west;
        if (!CanSpawnAt(start.position))
        {
            (start, finish) = (finish, start);
            if (!CanSpawnAt(start.position))
            {
                return;
            }
        }

        var prefab = customerPrefabs[Random.Range(0, customerPrefabs.Length)];
        Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(finish.position - start.position, Vector3.up));
        var customer = Instantiate(prefab, start.position, facing, transform);
        bool wantsToShop = (storeDay == null || storeDay.IsOpen) && Random.value < shopVisitChance;
        var wanted = wantsToShop ? catalog.ChooseShoppingList() : System.Array.Empty<StockOrderingTerminal.Product>();
        bool usesCrossing = farSide && (wanted.Length > 0 || Random.value < passersCrossChance);
        if (usesCrossing)
        {
            finish = finish == farEastEnd ? eastEnd : westEnd;
        }
        customer.Begin(shelves, storefront.position, entrance.position, finish.position, wanted, checkout, storeDay,
            usesCrossing ? crossing : null, farSide && !usesCrossing);
        customers.Add(customer);
    }

    // End shopping trips at closing while ordinary pedestrians keep their routes.
    public void CloseStore()
    {
        foreach (var customer in customers)
        {
            if (customer != null)
            {
                customer.EndShoppingDay();
            }
        }
    }

    // Leave a small gap at spawn points so new agents do not overlap.
    bool CanSpawnAt(Vector3 position)
    {
        foreach (var customer in customers)
        {
            if ((customer.transform.position - position).sqrMagnitude < 1.44f)
            {
                return false;
            }
        }
        return true;
    }
}
