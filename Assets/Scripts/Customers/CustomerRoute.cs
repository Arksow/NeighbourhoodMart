using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Walk a complete sidewalk route, with an optional detour to search the sales shelves.
[RequireComponent(typeof(NavMeshAgent))]
public sealed class CustomerRoute : MonoBehaviour
{
    enum Stop { Storefront, Inside, PreviewShelf, LookingAround, Shelf, Browsing, Checkout, WaitingAtCheckout, BackOutside, End }

    const float ShelfCheckSeconds = 10f;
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
    SalesShelf selectedShelf;
    int shoppingIndex;
    int unitsWanted;
    bool foundWantedProduct;
    bool triedBusyShelfDetour;
    int queuePosition = -1;
    public IReadOnlyList<BasketItem> Basket => basket;
    Vector3 storefront;
    Vector3 entrance;
    Vector3 end;
    Vector3 lookAt;
    Vector3 destination;
    Stop stop;
    float browseEnd;
    float legDeadline;


    // Only an entering or exiting shopper needs the automatic doors to open.
    public bool IsUsingStoreEntrance => stop == Stop.Inside || stop == Stop.BackOutside;
    public bool ReadyForCheckout => stop == Stop.WaitingAtCheckout && queuePosition == 0;

    // Start from the assigned sidewalk end and remember the optional shopping goal.
    public void Begin(SalesShelf[] salesShelves, Vector3 sidewalkCenter, Vector3 insideDoor, Vector3 destinationEnd,
        StockOrderingTerminal.Product[] goals, CheckoutCounter counter)
    {
        agent = GetComponent<NavMeshAgent>();
        path = new NavMeshPath();
        shelves = salesShelves;
        shoppingList = goals;
        checkout = counter;
        storefront = sidewalkCenter;
        entrance = insideDoor;
        end = destinationEnd;
        agent.speed = Random.Range(1.25f, 1.65f);
        agent.avoidancePriority = Random.Range(30, 70);
        gameObject.name = goals.Length > 0 ? "Customer · Shopping" : "Pedestrian";
        MoveTo(Stop.Storefront, storefront);
    }

    // Advance once a waypoint is reached, and face the shelf while browsing.
    void Update()
    {
        if (agent == null || !agent.isOnNavMesh)
        {
            return;
        }

        animator.SetBool(Moving, agent.velocity.sqrMagnitude > .01f);
        if (stop == Stop.Checkout || stop == Stop.WaitingAtCheckout)
        {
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
            case Stop.Storefront:
                MoveTo(shoppingList.Length > 0 ? Stop.Inside : Stop.End, shoppingList.Length > 0 ? entrance : end);
                break;
            case Stop.Inside:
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
        if (stop == Stop.End)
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
