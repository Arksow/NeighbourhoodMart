using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Walk a complete sidewalk route, with an optional detour to search the sales shelves.
[RequireComponent(typeof(NavMeshAgent))]
public sealed class CustomerRoute : MonoBehaviour
{
    enum Stop { CrossingApproach, WaitingToCross, Crossing, Storefront, Inside, PreviewShelf, LookingAround, Shelf, Browsing, Checkout, WaitingAtCheckout, BackOutside, End }

    const float ShelfCheckSeconds = 10f;
    const float CheckoutWarningSeconds = 60f;
    const float CheckoutLeaveSeconds = 90f;
    const int MinimumPriceTolerancePercent = 135;
    const int MaximumPriceTolerancePercent = 180;
    static readonly int Moving = Animator.StringToHash("Moving");
    [SerializeField] Animator animator;
    [SerializeField] Sprite missingProductReaction;

    NavMeshAgent agent;
    NavMeshPath path;
    SalesShelf[] shelves;
    StockOrderingTerminal.Product wanted;
    StockOrderingTerminal.Product[] shoppingList;
    readonly List<BasketItem> basket = new List<BasketItem>();
    CheckoutCounter checkout;
    StoreDayFlow storeDay;
    PedestrianCrossing crossing;
    SalesShelf selectedShelf;
    int shoppingIndex;
    int unitsWanted;
    bool foundWantedProduct;
    bool triedBusyShelfDetour;
    bool complainedAboutPrice;
    int priceTolerancePercent;
    int queuePosition = -1;
    public IReadOnlyList<BasketItem> Basket => basket;
    public bool MissedRequestedProduct { get; private set; }
    Vector3 storefront;
    Vector3 entrance;
    Vector3 end;
    Vector3 lookAt;
    Vector3 destination;
    Stop stop;
    float browseEnd;
    float legDeadline;
    float checkoutWaitStarted = -1f;
    bool warnedAboutCheckout;


    // Only an entering or exiting shopper needs the automatic doors to open.
    public bool IsUsingStoreEntrance => stop == Stop.Inside || stop == Stop.BackOutside;
    public bool ReadyForCheckout => stop == Stop.WaitingAtCheckout && queuePosition == 0;

    // Start from the assigned sidewalk end and remember the optional shopping goal.
    public void Begin(SalesShelf[] salesShelves, Vector3 sidewalkCenter, Vector3 insideDoor, Vector3 destinationEnd,
        StockOrderingTerminal.Product[] goals, CheckoutCounter counter, StoreDayFlow day = null,
        PedestrianCrossing roadCrossing = null, bool stayOnFarSide = false)
    {
        agent = GetComponent<NavMeshAgent>();
        path = new NavMeshPath();
        shelves = salesShelves;
        shoppingList = goals;
        checkout = counter;
        storeDay = day;
        crossing = roadCrossing;
        priceTolerancePercent = Random.Range(MinimumPriceTolerancePercent, MaximumPriceTolerancePercent + 1);
        storefront = sidewalkCenter;
        entrance = insideDoor;
        end = destinationEnd;
        agent.speed = Random.Range(1.25f, 1.65f);
        agent.avoidancePriority = Random.Range(30, 70);
        gameObject.name = goals.Length > 0 ? "Customer · Shopping" : "Pedestrian";
        if (crossing != null)
        {
            MoveTo(Stop.CrossingApproach, crossing.FarCurb);
        }
        else
        {
            MoveTo(stayOnFarSide ? Stop.End : Stop.Storefront, stayOnFarSide ? end : storefront);
        }
    }

    // Advance once a waypoint is reached, and face the shelf while browsing.
    void Update()
    {
        if (agent == null || !agent.isOnNavMesh)
        {
            return;
        }

        animator.SetBool(Moving, agent.velocity.sqrMagnitude > .01f);
        if (stop == Stop.WaitingToCross)
        {
            Face(crossing.StoreCurb);
            if (crossing.TryCross(this))
            {
                MoveTo(Stop.Crossing, crossing.StoreCurb);
            }
            return;
        }
        if (stop == Stop.Checkout || stop == Stop.WaitingAtCheckout)
        {
            if (CheckCheckoutWait(Time.time))
            {
                return;
            }
            UpdateQueuePosition();
            if (stop == Stop.WaitingAtCheckout)
            {
                Face(checkout.CounterPosition);
                return;
            }
        }

        if (stop == Stop.Browsing || stop == Stop.LookingAround)
        {
            Face(lookAt);
            if (Time.time >= browseEnd)
            {
                if (stop == Stop.LookingAround)
                {
                    NextProduct();
                }
                else
                {
                    FinishShelfCheck();
                }
            }
            return;
        }

        if (Time.time >= legDeadline || (!agent.pathPending && agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete))
        {
            LeaveAfterFailedRoute();
            return;
        }
        if (agent.pathPending)
        {
            return;
        }
        float stopDistance = agent.stoppingDistance + .09f;
        if ((transform.position - destination).sqrMagnitude <= stopDistance * stopDistance
            || (agent.hasPath && agent.remainingDistance <= stopDistance))
        {
            Arrive();
        }
    }

    // Follow the sidewalk, enter for a product, inspect a shelf, then continue to the far end.
    void Arrive()
    {
        switch (stop)
        {
            case Stop.CrossingApproach:
                PauseAt(Stop.WaitingToCross, 0f);
                break;
            case Stop.Crossing:
                crossing.Release(this);
                MoveTo(Stop.Storefront, storefront);
                break;
            case Stop.Storefront:
                MoveTo(shoppingList.Length > 0 ? Stop.Inside : Stop.End, shoppingList.Length > 0 ? entrance : end);
                break;
            case Stop.Inside:
                storeDay?.RecordVisit();
                if (!TryBrowseDisplay(Stop.PreviewShelf))
                {
                    NextProduct();
                }
                break;
            case Stop.PreviewShelf:
                PauseAt(Stop.LookingAround, ShelfCheckSeconds);
                break;
            case Stop.Shelf:
                PauseAt(Stop.Browsing, ShelfCheckSeconds);
                break;
            case Stop.Checkout:
                if (checkoutWaitStarted < 0f)
                {
                    checkoutWaitStarted = Time.time;
                }
                PauseAt(Stop.WaitingAtCheckout, 0f);
                break;
            case Stop.BackOutside:
                MoveTo(Stop.End, end);
                break;
            case Stop.End:
                Destroy(gameObject);
                break;
        }
    }

    // Look at another free display. Only the opening browse requires visible stock.
    bool TryBrowseDisplay(Stop next, SalesShelf previous = null)
    {
        int start = Random.Range(0, shelves.Length);
        for (int i = 0; i < shelves.Length; i++)
        {
            SalesShelf candidate = shelves[(start + i) % shelves.Length];
            if (candidate == null || candidate == previous || candidate.IsOccupied ||
                (next == Stop.PreviewShelf && (!candidate.HasStock || candidate.Stocks(shoppingList[0].ShelfModel))))
            {
                continue;
            }
            if (TryGetPath(candidate.CustomerApproach, out Vector3 position) && VisitShelf(candidate, next, position))
            {
                return true;
            }
        }
        return false;
    }

    // Start the next item on the list, or join the cashier line with the basket.
    void NextProduct()
    {
        ReleaseShelf();
        if (shoppingIndex == shoppingList.Length)
        {
            if (basket.Count > 0 && checkout != null && checkout.Join(this))
            {
                UpdateQueuePosition();
                return;
            }
            LeaveShop();
            return;
        }

        wanted = shoppingList[shoppingIndex++];
        unitsWanted = Random.Range(1, 4);
        foundWantedProduct = false;
        triedBusyShelfDetour = false;
        if (!FindProductShelf(out _, out bool busy))
        {
            triedBusyShelfDetour = busy;
            BrowseElsewhere();
        }
    }

    // Browse a free shelf or wait briefly if every reachable fixture has been claimed.
    void BrowseElsewhere(SalesShelf previous = null)
    {
        if (!TryBrowseDisplay(Stop.Shelf, previous))
        {
            lookAt = transform.position + transform.forward;
            PauseAt(Stop.Browsing, ShelfCheckSeconds);
        }
    }

    // Stop and face the display before checking stock.
    void PauseAt(Stop state, float wait)
    {
        agent.isStopped = true;
        agent.ResetPath();
        agent.velocity = Vector3.zero;
        animator.SetBool(Moving, false);
        stop = state;
        browseEnd = Time.time + wait;
    }

    // Check the current display, then search the whole store before reacting.
    void FinishShelfCheck()
    {
        SalesShelf checkedShelf = selectedShelf;
        if (checkedShelf != null && checkedShelf.Stocks(wanted.ShelfModel) &&
            wanted.Price.UnitCents * 100L > wanted.Price.UnitCostCents * (long)priceTolerancePercent)
        {
            // All shelves share this price, so skip this product and continue shopping.
            storeDay?.RecordOverpricedProduct(!complainedAboutPrice);
            complainedAboutPrice = true;
            CustomerReaction.Show(transform, animator.transform, agent.height + .19f, missingProductReaction);
            NextProduct();
            return;
        }

        while (unitsWanted > 0 && checkedShelf != null)
        {
            var item = checkedShelf.TakeUnit(wanted.ShelfModel);
            if (item == null)
            {
                break;
            }

            basket.Add(item);
            unitsWanted--;
            foundWantedProduct = true;
        }
        ReleaseShelf();

        if (unitsWanted > 0)
        {
            if (FindProductShelf(out bool available, out bool busy))
            {
                return;
            }
            if (busy && !triedBusyShelfDetour)
            {
                triedBusyShelfDetour = true;
                BrowseElsewhere(checkedShelf);
                return;
            }
            if (!foundWantedProduct && !available)
            {
                ShowMissingProduct();
            }
        }
        NextProduct();
    }

    // Wait independently in line until this shopper's first item is scanned.
    bool CheckCheckoutWait(float now)
    {
        if (checkoutWaitStarted < 0f || checkout == null || checkout.HasStartedScanning(this))
        {
            return false;
        }

        float waited = now - checkoutWaitStarted;
        if (waited >= CheckoutLeaveSeconds)
        {
            CustomerReaction.Show(transform, animator.transform, agent.height + .19f, missingProductReaction);
            DropBasket();
            LeaveShop();
            return true;
        }
        if (waited >= CheckoutWarningSeconds && !warnedAboutCheckout)
        {
            warnedAboutCheckout = true;
            CustomerReaction.Show(transform, animator.transform, agent.height + .19f, missingProductReaction);
        }
        return false;
    }

    // Scatter each unpaid unit on the walkable floor near the shopper's position.
    void DropBasket()
    {
        for (int i = 0; i < basket.Count; i++)
        {
            Vector3 spread = Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (.28f + .08f * (i % 3));
            Vector3 floor = transform.position;
            if (NavMesh.SamplePosition(floor + spread, out var hit, .25f, agent.areaMask))
            {
                floor = hit.position;
            }
            basket[i].DropToFloor(floor + Vector3.up * (.34f + .07f * i));
        }
        basket.Clear();
    }

    // Guide waiting customers to their current position in the cashier queue.
    void UpdateQueuePosition()
    {
        if (checkout == null || !checkout.TryGetQueuePosition(this, out int index, out Vector3 position))
        {
            LeaveShop();
            return;
        }
        if (index != queuePosition)
        {
            queuePosition = index;
            MoveTo(Stop.Checkout, position);
        }
    }

    // Finish the basket after payment and then leave through the front door.
    public void CompleteCheckout(bool shortChanged)
    {
        if (shortChanged)
        {
            CustomerReaction.Show(transform, animator.transform, agent.height + .19f, missingProductReaction);
        }
        SettleBasket(true);
        LeaveShop();
    }

    // Send approaching shoppers past the store, and route those inside back out.
    public void EndShoppingDay()
    {
        if (shoppingList.Length == 0 || stop == Stop.BackOutside || stop == Stop.End)
        {
            return;
        }
        if (stop == Stop.Storefront)
        {
            MoveTo(Stop.End, end);
            return;
        }
        if (stop == Stop.CrossingApproach || stop == Stop.WaitingToCross || stop == Stop.Crossing)
        {
            shoppingList = System.Array.Empty<StockOrderingTerminal.Product>();
            return;
        }
        LeaveShop();
    }

    // Give stock back if the shopper cannot finish the sale.
    void LeaveShop()
    {
        ReleaseShelf();
        checkout?.Remove(this);
        SettleBasket(false);
        MoveTo(Stop.BackOutside, storefront);
    }

    void SettleBasket(bool sold)
    {
        foreach (var item in basket)
        {
            item.Settle(sold);
        }
        basket.Clear();
    }

    // Keep shoppers facing the shelf or cash register while waiting.
    void Face(Vector3 point)
    {
        Vector3 direction = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
        if (direction.sqrMagnitude > .001f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 270f * Time.deltaTime);
        }
    }

    // Show a reaction only for a shopper who did not find the desired product.
    void ShowMissingProduct()
    {
        MissedRequestedProduct = true;
        storeDay?.RecordMissingProduct();
        CustomerReaction.Show(transform, animator.transform, agent.height + .19f, missingProductReaction);
    }

    // Prefer an unoccupied shelf with the product, but count stock on occupied shelves too.
    bool FindProductShelf(out bool available, out bool busy)
    {
        available = false;
        busy = false;
        SalesShelf best = null;
        Vector3 point = default;
        float closest = float.PositiveInfinity;
        foreach (var shelf in shelves)
        {
            if (shelf == null || !shelf.Stocks(wanted.ShelfModel))
            {
                continue;
            }

            available = true;
            if (shelf.IsOccupied)
            {
                busy = true;
                continue;
            }
            Vector3 approach = shelf.CustomerApproach;
            float distance = (approach - transform.position).sqrMagnitude;
            if (distance >= closest || !TryGetPath(approach, out Vector3 reachable))
            {
                continue;
            }

            best = shelf;
            closest = distance;
            point = reachable;
        }
        return best != null && VisitShelf(best, Stop.Shelf, point);
    }

    // Claim the shelf before walking so two shoppers do not choose the same fixture.
    bool VisitShelf(SalesShelf shelf, Stop next, Vector3 point)
    {
        if (!shelf.TryReserve(this))
        {
            return false;
        }
        selectedShelf = shelf;
        lookAt = shelf.transform.position;
        MoveTo(next, point);
        return true;
    }

    void ReleaseShelf()
    {
        if (selectedShelf != null)
        {
            selectedShelf.Release(this);
        }
        selectedShelf = null;
    }

    // Follow only complete paths. A blocked route falls back to leaving rather than idling forever.
    void MoveTo(Stop next, Vector3 target)
    {
        stop = next;
        if (TryGetPath(target, out destination))
        {
            agent.isStopped = false;
            if (agent.SetPath(path))
            {
                legDeadline = Time.time + 35f;
                return;
            }
        }
        LeaveAfterFailedRoute();
    }

    // Project the target onto the walkable surface and check the full route.
    bool TryGetPath(Vector3 target, out Vector3 reachable)
    {
        reachable = default;
        if (!agent.isOnNavMesh || !NavMesh.SamplePosition(target, out var hit, .46f, agent.areaMask))
        {
            return false;
        }

        reachable = hit.position;
        return agent.CalculatePath(reachable, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    // End the trip if a complete route to the despawn point is unavailable.
    void LeaveAfterFailedRoute()
    {
        ReleaseShelf();
        if (stop == Stop.End || stop == Stop.CrossingApproach || stop == Stop.Crossing)
        {
            Destroy(gameObject);
        }
        else
        {
            checkout?.Remove(this);
            SettleBasket(false);
            MoveTo(Stop.End, end);
        }
    }

    // Free the shelf immediately if the customer is disabled or removed.
    void OnDisable()
    {
        crossing?.Release(this);
        ReleaseShelf();
    }

    // Return any unpaid goods when a route is interrupted.
    void OnDestroy()
    {
        if (checkout != null)
        {
            checkout.Remove(this);
        }
        SettleBasket(false);
    }
}
