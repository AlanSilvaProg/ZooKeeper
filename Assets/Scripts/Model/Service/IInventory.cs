using System;

interface IInventory
{
    event Action InventoryUpdate;

    int GetAmount(CollectableType type);
    bool Use(CollectableType type, int quantity);
    void Collect(CollectableType type, int quantity);
}
