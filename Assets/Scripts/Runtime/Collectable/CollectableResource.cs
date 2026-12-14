using UnityEngine;

public class CollectableResource : Clickable
{
    protected override int DefaultPriority => 1;

    [SerializeField] private CollectableType _collectableType;
    [SerializeField] private int _collectAmountPerClick = 1;

    public CollectableType Type => _collectableType;

    private IInventory _inventory;
    private IAudio _audio;

    private void Start()
    {
        ServiceLocator.TryGet(out _inventory);
        ServiceLocator.TryGet(out _audio);
    }

    public override void Click()
    {
        if (_inventory.IsFull(_collectableType)) return;

        int limit = _inventory.GetLimit(_collectableType);
        int amount = limit < int.MaxValue ? limit - _inventory.GetAmount(_collectableType) : _collectAmountPerClick;

        _inventory.Collect(_collectableType, amount);
        _audio?.Play(SoundType.COLLECT);
    }
}
