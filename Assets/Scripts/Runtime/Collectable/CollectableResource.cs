using UnityEngine;

public class CollectableResource : Clickable
{
    [SerializeField] private CollectableType _collectableType;
    [SerializeField] private int _collectAmountPerClick = 1;

    private IInventory _inventory;

    private void Start() => ServiceLocator.TryGet(out _inventory);

    public override void Click()
    {
        _inventory.Collect(_collectableType, _collectAmountPerClick);
    }
}
