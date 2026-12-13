using UnityEngine;

interface IVisitorSpots
{
    bool TryReserve(out Animal animal, out int slot, out Vector3 position);
    void Release(Animal animal, int slot);
    Vector3 RandomPathPoint();
}
