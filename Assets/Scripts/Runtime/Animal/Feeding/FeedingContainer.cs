using System;
using UnityEngine;

public class FeedingContainer : Clickable
{
    protected override int DefaultPriority => 1;

    [SerializeField] private CollectableType _resourceType;
    [SerializeField] private int _costPerClick = 1;
    [SerializeField] private int _capacity = 2;
    [SerializeField] private MeshFilter _meshFilter;
    [SerializeField] private Mesh _fullMesh;
    [SerializeField] private Mesh _emptyMesh;
    [SerializeField] private ContainerState _initialState = ContainerState.EMPTY;

    private int _storedAmount = 0;

    private IInventory _inventory;
    private IAudio _audio;
    private ContainerState _state = ContainerState.EMPTY;

    public int Capacity => _capacity;
    public int StoredAmount => _storedAmount;
    public ContainerState State => _state;
    public CollectableType ResourceType => _resourceType;

    public event Action StateUpdatedEvent;
    public event Action StoredAmountChanged;

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();

        if (_meshFilter == null)
        {
            TryGetComponent<MeshFilter>(out _meshFilter);
        }
    }
#endif

    private void Start()
    {
        ServiceLocator.TryGet(out _inventory);
        ServiceLocator.TryGet(out _audio);
        SetState(_initialState);
    }

    public override void Click()
    {
        if (_state == ContainerState.FULL) return;

        if (_inventory == null && !ServiceLocator.TryGet(out _inventory)) return;

        var cost = Mathf.Min(_inventory.GetAmount(_resourceType), _costPerClick);

        cost = Mathf.Min(_capacity - _storedAmount, cost);

        if (cost > 0 && _inventory.Use(_resourceType, cost))
        {
            _storedAmount += cost;
            StoredAmountChanged?.Invoke();
            _audio?.Play(SoundType.FEED);

            if (_storedAmount >= _capacity)
            {
                SetState(ContainerState.FULL);
            }
        }
    }

    public void Empty()
    {
        _storedAmount = 0;
        StoredAmountChanged?.Invoke();
        SetState(ContainerState.EMPTY);
    }

    private void SetState(ContainerState state)
    {
        _state = state;

        if (_meshFilter != null)
        {
            Mesh mesh = state == ContainerState.FULL ? _fullMesh : _emptyMesh;
            if (mesh != null) _meshFilter.sharedMesh = mesh;
        }

        StateUpdatedEvent?.Invoke();
    }
}
