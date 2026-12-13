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

    public Transform VisitorViewPoint => _visitorViewPoint;

    public event Action TreatFinished;

    private IInventory _inventory;
    private ICollectFlyEffect _flyEffect;
    private bool _isActive;
    private bool _treatFinished;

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

        PlayHappy();
        GiveStars(_treatStarReward);
        TreatFinished?.Invoke();
    }

    public void EnableState(bool state, bool showNeedImmediately = false)
    {
        gameObject.SetActive(state);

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

        _revealSystem.RevealSequence(ActivateNeeds);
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

        PlayHappy();
        GiveStars(_petStarReward);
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
        if (amount <= 0) return;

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
