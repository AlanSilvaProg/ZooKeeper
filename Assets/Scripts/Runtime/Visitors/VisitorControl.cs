using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class VisitorControl : Service, IVisitorSpots
{
    [SerializeField] private Visitor[] _prefabs;
    [SerializeField] private Transform[] _gatePoints;
    [SerializeField] private int _maxVisitors = 10;
    [SerializeField] private Vector2 _spawnInterval = new Vector2(2f, 5f);
    [SerializeField] private int _slotsPerAnimal = 4;
    [SerializeField] private float _slotSpacing = 1.1f;
    [SerializeField] private Bounds _wanderArea;

    private readonly Stack<Visitor> _pool = new Stack<Visitor>();
    private readonly Dictionary<Animal, bool[]> _slots = new Dictionary<Animal, bool[]>();
    private readonly List<Animal> _candidates = new List<Animal>();

    private IUnlockedAnimals _unlockedAnimals;
    private int _activeCount;

    public override void DoRegistry() => ServiceLocator.Register<IVisitorSpots>(this);

    private void OnDestroy() => ServiceLocator.Unregister<IVisitorSpots>(this);

    private void Start() => StartCoroutine(SpawnLoop());

    public bool TryReserve(out Animal animal, out int slot, out Vector3 position)
    {
        animal = null;
        slot = -1;
        position = Vector3.zero;

        if (_unlockedAnimals == null && !ServiceLocator.TryGet(out _unlockedAnimals)) return false;

        _candidates.Clear();

        foreach (var candidate in _unlockedAnimals.Unlocked)
        {
            if (candidate.VisitorViewPoint != null && FreeSlotCount(candidate) > 0) _candidates.Add(candidate);
        }

        if (_candidates.Count == 0) return false;

        animal = _candidates[Random.Range(0, _candidates.Count)];
        bool[] taken = SlotsOf(animal);

        int skip = Random.Range(0, FreeSlotCount(animal));

        for (int i = 0; i < taken.Length; i++)
        {
            if (taken[i]) continue;

            if (skip-- > 0) continue;

            slot = i;
            break;
        }

        taken[slot] = true;

        Transform view = animal.VisitorViewPoint;
        position = view.position + view.right * (slot - (taken.Length - 1) * 0.5f) * _slotSpacing;

        return true;
    }

    public void Release(Animal animal, int slot)
    {
        if (_slots.TryGetValue(animal, out bool[] taken)) taken[slot] = false;
    }

    public Vector3 RandomPathPoint()
    {
        Vector3 point = new Vector3(
            Random.Range(_wanderArea.min.x, _wanderArea.max.x),
            _wanderArea.center.y,
            Random.Range(_wanderArea.min.z, _wanderArea.max.z));

        return NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : point;
    }

    private bool[] SlotsOf(Animal animal)
    {
        if (!_slots.TryGetValue(animal, out bool[] taken))
        {
            taken = new bool[_slotsPerAnimal];
            _slots[animal] = taken;
        }

        return taken;
    }

    private int FreeSlotCount(Animal animal)
    {
        int free = 0;

        foreach (bool taken in SlotsOf(animal))
        {
            if (!taken) free++;
        }

        return free;
    }

    private IEnumerator SpawnLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(_spawnInterval.x, _spawnInterval.y));

            if (_activeCount < _maxVisitors) Spawn();
        }
    }

    private void Spawn()
    {
        Vector3 gate = _gatePoints[Random.Range(0, _gatePoints.Length)].position;
        Visitor visitor;

        if (_pool.Count > 0)
        {
            visitor = _pool.Pop();
            visitor.gameObject.SetActive(true);
        }
        else
        {
            visitor = Instantiate(_prefabs[Random.Range(0, _prefabs.Length)], gate, Quaternion.identity, transform);
            visitor.Left += Recycle;
        }

        _activeCount++;
        visitor.StartBehaviour(gate);
    }

    private void Recycle(Visitor visitor)
    {
        visitor.gameObject.SetActive(false);
        _pool.Push(visitor);
        _activeCount--;
    }
}
