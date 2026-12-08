using UnityEngine;

// Manage the tier placement and retrieval of intact cartons in the stockroom.
public sealed class StockroomRack : MonoBehaviour
{
    [SerializeField] string rackName;
    [SerializeField] Transform[] bays;

    public string RackName => rackName;
    public int BayCount => bays.Length;
    public int Revision { get; private set; }

    // Choose the highest tier beneath the player's aim.
    public int AimedBay(float worldY)
    {
        int selected = 0;
        for (int i = 1; i < bays.Length; i++)
        {
            if (worldY >= bays[i].position.y - .035f)
            {
                selected = i;
            }
        }
        return selected;
    }

    // Read the actual carton GameObject mounted on a rack tier.
    public PickableBox CartonIn(int bay)
    {
        return bays[bay].GetComponentInChildren<PickableBox>();
    }

    // Reserve an empty tier by mounting the carried carton there.
    public bool TryStore(PickableBox carton, int bay)
    {
        if (!carton.IsHeld || carton.IsLooseStock || CartonIn(bay) != null)
        {
            return false;
        }
        carton.StoreOn(bays[bay]);
        Revision++;
        return true;
    }

    // Mark the rack summary as changed once pickup removes the carton.
    public void ConfirmRetrieval()
    {
        Revision++;
    }
}
