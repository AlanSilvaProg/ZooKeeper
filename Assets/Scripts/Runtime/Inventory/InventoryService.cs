using System;
using System.Collections.Generic;

public class InventoryService : Service, IInventory
{
    private IDictionary<CollectableType, int> _inventory = new Dictionary<CollectableType, int>();

    public event Action InventoryUpdate;

    public override void DoRegistry() => ServiceLocator.Register<IInventory>(this);

    public void Collect(CollectableType type, int quantity)
    {
        if (quantity <= 0) return;

        _inventory.TryGetValue(type, out int currentQuantity);
        _inventory[type] = currentQuantity + quantity;
        InventoryUpdate?.Invoke();
    }

    public int GetAmount(CollectableType type)
    {
        if (!_inventory.TryGetValue(type, out int currentQuantity))
            return 0;
        return currentQuantity;
    }

    public bool Use(CollectableType type, int quantity)
    {
        if (quantity <= 0 || !_inventory.TryGetValue(type, out int currentQuantity) || currentQuantity < quantity)
            return false;

        _inventory[type] = currentQuantity - quantity;
        InventoryUpdate?.Invoke();
        return true;
    }
}
