using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public class Visitor : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private NavMeshAgent _agent;
    [SerializeField] private GameObject _bubble;
    [SerializeField] private TextMeshProUGUI _bubbleText;
    [SerializeField] private Vector2 _observeDuration = new Vector2(2f, 4f);
    [SerializeField] private Vector2 _randomStopDuration = new Vector2(1.5f, 3f);
    [SerializeField, Range(0f, 1f)] private float _randomStopChance = 0.15f;
    [SerializeField] private Vector2 _speedRange = new Vector2(2.2f, 2.8f);
    [SerializeField] private Vector2Int _walkingPriority = new Vector2Int(30, 90);
    [SerializeField] private int _standingPriority = 10;
    [SerializeField] private float _faceSpeed = 360f;
    [SerializeField] private float _curveMinDistance = 8f;
    [SerializeField] private float _curveOffset = 1.2f;
    [SerializeField] private float _exitLaneOffset = 1.5f;
    [SerializeField] private float _moveTimeout = 90f;
    [SerializeField] private int _slotRetries = 1;
    [SerializeField] private int _starReward = 1;
    [SerializeField] private float _bubbleDuration = 1.2f;

    private readonly int r_walkingAnimatorHash = Animator.StringToHash("Walk");

    private NavMeshPath _path;
    private IVisitorSpots _spots;
    private ICollectFlyEffect _flyEffect;
    private IInventory _inventory;
    private ICallToAction _callToAction;
    private Camera _camera;
    private Vector3 _exit;
    private bool _isWalking;

    public event Action<Visitor> Left;

    private void Awake() => _path = new NavMeshPath();

    private void Update()
    {
        bool moving = !_agent.isStopped && _agent.velocity.sqrMagnitude > 0.04f;

        if (moving == _isWalking) return;

        if (moving) SetIsWalking();
        else SetIsIdle();
    }

    public void StartBehaviour(Vector3 gatePoint)
    {
        _camera = Camera.main;
        _exit = gatePoint + Vector3.right * _exitLaneOffset;

        ServiceLocator.TryGet(out _spots);

        _bubble.SetActive(false);
        _agent.speed = Random.Range(_speedRange.x, _speedRange.y);
        _agent.Warp(gatePoint);
        SetIsIdle();

        StartCoroutine(Behaviour());
    }

    private IEnumerator Behaviour()
    {
        if (Random.value < _randomStopChance) yield return RandomStop();

        bool found = _spots.TryReserve(out Animal animal, out int slot, out Vector3 spot);

        for (int i = 0; !found && i < _slotRetries; i++)
        {
            yield return RandomStop();

            found = _spots.TryReserve(out animal, out slot, out spot);
        }

        if (found)
        {
            yield return GoTo(spot);
            yield return Watch(animal.VisitorViewPoint);

            _spots.Release(animal, slot);

            yield return Reward();
        }

        if (Random.value < _randomStopChance) yield return RandomStop();

        yield return GoTo(_exit);

        Left?.Invoke(this);
    }

    private IEnumerator RandomStop()
    {
        yield return GoTo(_spots.RandomPathPoint());

        Stand();

        yield return new WaitForSeconds(Random.Range(_randomStopDuration.x, _randomStopDuration.y));
    }

    private IEnumerator GoTo(Vector3 destination)
    {
        _agent.isStopped = false;
        _agent.updateRotation = true;
        _agent.avoidancePriority = Random.Range(_walkingPriority.x, _walkingPriority.y);

        if (TryCurvePoint(destination, out Vector3 via)) yield return MoveTo(via, 0.6f);

        yield return MoveTo(destination, 0.1f);
    }

    private IEnumerator MoveTo(Vector3 target, float tolerance)
    {
        _agent.SetDestination(target);

        float timeout = Time.time + _moveTimeout;

        yield return null;

        while (Time.time < timeout && _agent.pathStatus != NavMeshPathStatus.PathInvalid &&
            (_agent.pathPending || _agent.remainingDistance > tolerance + _agent.stoppingDistance))
        {
            yield return null;
        }
    }

    private bool TryCurvePoint(Vector3 destination, out Vector3 point)
    {
        point = destination;

        if (!NavMesh.CalculatePath(transform.position, destination, NavMesh.AllAreas, _path)) return false;

        Vector3[] corners = _path.corners;
        int longest = -1;
        float longestLength = _curveMinDistance;

        for (int i = 0; i < corners.Length - 1; i++)
        {
            float length = (corners[i + 1] - corners[i]).magnitude;

            if (length <= longestLength) continue;

            longestLength = length;
            longest = i;
        }

        if (longest < 0) return false;

        Vector3 from = corners[longest];
        Vector3 to = corners[longest + 1];
        Vector3 side = Vector3.Cross(to - from, Vector3.up).normalized;
        Vector3 candidate = Vector3.Lerp(from, to, Random.Range(0.35f, 0.65f)) + side * Random.Range(-_curveOffset, _curveOffset);

        if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, _curveOffset, NavMesh.AllAreas)) return false;

        point = hit.position;
        return true;
    }

    private void Stand()
    {
        _agent.isStopped = true;
        _agent.velocity = Vector3.zero;
        _agent.avoidancePriority = _standingPriority;
    }

    private IEnumerator Watch(Transform view)
    {
        Stand();
        _agent.updateRotation = false;

        Quaternion target = Quaternion.Euler(0f, view.eulerAngles.y, 0f);

        while (Quaternion.Angle(transform.rotation, target) > 1f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, _faceSpeed * Time.deltaTime);
            yield return null;
        }

        transform.rotation = target;

        yield return new WaitForSeconds(Random.Range(_observeDuration.x, _observeDuration.y));
    }

    private IEnumerator Reward()
    {
        if (_camera != null) _bubble.transform.rotation = _camera.transform.rotation;

        _bubbleText.SetText("+" + _starReward);
        _bubble.SetActive(true);

        GiveStars(_starReward, _bubble.transform.position);

        yield return new WaitForSeconds(_bubbleDuration);

        _bubble.SetActive(false);
    }

    private void GiveStars(int amount, Vector3 origin)
    {
        if (amount <= 0) return;

        if (_callToAction == null) ServiceLocator.TryGet(out _callToAction);
        if (_callToAction != null && _callToAction.IsShowing) return;

        if (ServiceLocator.TryGet(out _flyEffect))
        {
            _flyEffect.Play(origin, CollectableType.STAR, amount);
            return;
        }

        if (_inventory == null && !ServiceLocator.TryGet(out _inventory)) return;

        _inventory.Collect(CollectableType.STAR, amount);
    }

    private void SetIsIdle()
    {
        _isWalking = false;
        _animator.SetBool(r_walkingAnimatorHash, false);
    }

    private void SetIsWalking()
    {
        _isWalking = true;
        _animator.SetBool(r_walkingAnimatorHash, true);
    }
}
