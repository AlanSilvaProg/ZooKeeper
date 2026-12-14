using System;
using System.Collections.Generic;
using UnityEngine;

public class InventoryService : Service, IInventory
{
    [Serializable]
    private struct TypeLimit
    {
        public CollectableType Type;
        public int Max;
    }

    [SerializeField] private TypeLimit[] _limits;

    private IDictionary<CollectableType, int> _inventory = new Dictionary<CollectableType, int>();
    private ICallToAction _callToAction;

    public event Action InventoryUpdate;

    public override void DoRegistry() => ServiceLocator.Register<IInventory>(this);

    public void Collect(CollectableType type, int quantity)
    {
        if (quantity <= 0) return;

        if (type == CollectableType.STAR)
        {
            if (_callToAction == null) ServiceLocator.TryGet(out _callToAction);
            if (_callToAction != null && _callToAction.IsShowing) return;
        }

        _inventory.TryGetValue(type, out int currentQuantity);
        int next = (int)Mathf.Min((long)currentQuantity + quantity, GetLimit(type));

        if (next <= currentQuantity) return;

        _inventory[type] = next;
        InventoryUpdate?.Invoke();
    }

    public int GetAmount(CollectableType type)
    {
        if (!_inventory.TryGetValue(type, out int currentQuantity))
            return 0;
        return currentQuantity;
    }

    public int GetLimit(CollectableType type)
    {
        if (type == CollectableType.STAR || _limits == null) return int.MaxValue;

        for (int i = 0; i < _limits.Length; i++)
        {
            if (_limits[i].Type == type && _limits[i].Max > 0) return _limits[i].Max;
        }

        return int.MaxValue;
    }

    public bool IsFull(CollectableType type) => GetAmount(type) >= GetLimit(type);

    public bool Use(CollectableType type, int quantity)
    {
        if (quantity <= 0 || !_inventory.TryGetValue(type, out int currentQuantity) || currentQuantity < quantity)
            return false;

        _inventory[type] = currentQuantity - quantity;
        InventoryUpdate?.Invoke();
        return true;
    }
}
