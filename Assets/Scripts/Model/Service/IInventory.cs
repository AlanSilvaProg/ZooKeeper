using System;

interface IInventory
{
    event Action InventoryUpdate;

    int GetAmount(CollectableType type);
    int GetLimit(CollectableType type);
    bool IsFull(CollectableType type);
    bool Use(CollectableType type, int quantity);
    void Collect(CollectableType type, int quantity);
}
