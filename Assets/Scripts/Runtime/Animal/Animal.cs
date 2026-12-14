using System;
using UnityEngine;

public class Animal : Clickable
{
    [SerializeField] private FeedingContainer[] _feedingContainers;
    [SerializeField] private RevealSystem _revealSystem;
    [SerializeField] private AnimalNeedBalloon _needBalloon;
    [SerializeField] private TweenAnimation[] _happyTweens;
    [SerializeField] private Transform _rewardOrigin;
    [SerializeField] private Transform _visitorViewPoint;
    [SerializeField] private int _treatStarReward = 10;
    [SerializeField] private int _petStarReward = 2;

    public FeedingContainer[] FeedingContainers => _feedingContainers;
    public AnimalNeedBalloon NeedBalloon => _needBalloon;
    public Transform VisitorViewPoint => _visitorViewPoint;

    public event Action TreatFinished;
    public event Action Petted;

    private IInventory _inventory;
    private ICollectFlyEffect _flyEffect;
    private IAudio _audio;
    private ICallToAction _callToAction;
    private bool _isActive;
    private bool _treatFinished;
    private const float FlatBoundsHeight = 0.05f;

    private static readonly System.Collections.Generic.List<Renderer> _focusRenderers = new System.Collections.Generic.List<Renderer>();

    private Bounds _focusBounds;
    private bool _hasFocusBounds;

    public float RevealDuration => _revealSystem != null ? _revealSystem.Duration : 0f;

    public bool TryGetFocusBounds(out Bounds bounds)
    {
        bounds = _focusBounds;
        return _hasFocusBounds;
    }

    private void Awake() => CacheFocusBounds();

    private void CacheFocusBounds()
    {
        GetComponentsInChildren(true, _focusRenderers);
        _hasFocusBounds = false;

        for (int i = 0; i < _focusRenderers.Count; i++)
        {
            Renderer current = _focusRenderers[i];
            if (!(current is MeshRenderer) && !(current is SkinnedMeshRenderer)) continue;

            Bounds bounds = current.bounds;
            if (bounds.size.y < FlatBoundsHeight) continue;

            if (!_hasFocusBounds)
            {
                _focusBounds = bounds;
                _hasFocusBounds = true;
            }
            else
            {
                _focusBounds.Encapsulate(bounds);
            }
        }

        _focusRenderers.Clear();
    }

    private void Start()
    {
        foreach (var container in _feedingContainers) 
        {
            container.StateUpdatedEvent += FeedingContainerStateUpdated;
        }
    }

    private void OnDestroy()
    {
        foreach (var container in _feedingContainers)
        {
            if (container != null) container.StateUpdatedEvent -= FeedingContainerStateUpdated;
        }
    }

    private void FeedingContainerStateUpdated()
    {
        if (!_isActive || _treatFinished) return;

        FeedingContainer need = GetCurrentNeed();

        if (need == null)
        {
            _needBalloon.Hide(TreatFinishedSequence);
            return;
        }

        if (need != _needBalloon.Current) _needBalloon.Display(need);
    }

    private FeedingContainer GetCurrentNeed()
    {
        foreach (var container in _feedingContainers)
        {
            if (container.State != ContainerState.FULL) return container;
        }

        return null;
    }

    private void TreatFinishedSequence()
    {
        if (_treatFinished) return;

        _treatFinished = true;

        PlayAudio(SoundType.SUCCESS);
        PlayHappy();
        GiveStars(_treatStarReward);
        TreatFinished?.Invoke();
    }

    public void EnableState(bool state, bool showNeedImmediately = false)
    {
        gameObject.SetActive(state);
        _revealSystem.SetRevealedObjectsActive(state);

        if (!state)
        {
            _isActive = false;
            return;
        }

        if (showNeedImmediately)
        {
            _revealSystem.RevealSequence();
            ActivateNeeds();
            return;
        }

        PlayAudio(SoundType.REVEAL);
        _revealSystem.RevealSequence(ActivateNeeds);
    }

    private bool IsCallToActionShowing()
    {
        if (_callToAction == null) ServiceLocator.TryGet(out _callToAction);
        return _callToAction != null && _callToAction.IsShowing;
    }

    private void PlayAudio(SoundType type)
    {
        if (_audio == null) ServiceLocator.TryGet(out _audio);
        _audio?.Play(type);
    }

    private void ActivateNeeds()
    {
        _isActive = true;
        FeedingContainerStateUpdated();
    }

    public override void Click() => Pet();

    private void Pet()
    {
        if (!_treatFinished || IsHappyPlaying()) return;

        PlayAudio(SoundType.PET);
        PlayHappy();
        GiveStars(_petStarReward);
        Petted?.Invoke();
    }

    private bool IsHappyPlaying()
    {
        foreach (var tween in _happyTweens)
        {
            if (tween.IsPlaying) return true;
        }

        return false;
    }

    private void PlayHappy()
    {
        foreach (var tween in _happyTweens)
        {
            tween.Play();
        }
    }

    private void GiveStars(int amount)
    {
        if (amount <= 0 || IsCallToActionShowing()) return;

        if (ServiceLocator.TryGet(out _flyEffect))
        {
            Transform origin = _rewardOrigin != null ? _rewardOrigin : transform;
            _flyEffect.Play(origin.position, CollectableType.STAR, amount);
            return;
        }

        if (_inventory == null && !ServiceLocator.TryGet(out _inventory)) return;

        _inventory.Collect(CollectableType.STAR, amount);
    }
}
