using System.Collections.Generic;
using UnityEngine;

// Hold approaching traffic while pedestrians wait for the road to clear and cross.
public sealed class PedestrianCrossing : MonoBehaviour
{
    [SerializeField] Transform farCurb;
    [SerializeField] Transform storeCurb;
    [SerializeField] StreetTraffic[] traffic;
    [SerializeField, Min(.1f)] float halfWidth = 1.2f;

    readonly HashSet<CustomerRoute> pedestrians = new HashSet<CustomerRoute>();

    public Vector3 FarCurb => farCurb.position;
    public Vector3 StoreCurb => storeCurb.position;
    public bool InUse => pedestrians.Count > 0;

    public bool TryCross(CustomerRoute pedestrian)
    {
        pedestrians.Add(pedestrian);
        foreach (StreetTraffic vehicle in traffic)
        {
            if (vehicle != null && vehicle.OccupiesCrossing(transform.position.x, halfWidth))
            {
                return false;
            }
        }
        return true;
    }

    public void Release(CustomerRoute pedestrian) => pedestrians.Remove(pedestrian);

    public float LimitTravel(StreetTraffic vehicle, float direction, float distance)
    {
        if (InUse)
        {
            float stopLine = (transform.position.x - vehicle.transform.position.x) * direction - halfWidth - vehicle.HalfLength;
            if (stopLine >= -.01f)
            {
                distance = Mathf.Min(distance, Mathf.Max(0f, stopLine));
            }
        }

        // Maintain a gap behind a car that has stopped for pedestrians.
        foreach (StreetTraffic other in traffic)
        {
            if (other == null || other == vehicle || Mathf.Abs(other.transform.position.z - vehicle.transform.position.z) > .3f)
            {
                continue;
            }
            float ahead = (other.transform.position.x - vehicle.transform.position.x) * direction;
            if (ahead > 0f)
            {
                distance = Mathf.Min(distance, Mathf.Max(0f, ahead - other.HalfLength - vehicle.HalfLength - .4f));
            }
        }
        return distance;
    }
}
