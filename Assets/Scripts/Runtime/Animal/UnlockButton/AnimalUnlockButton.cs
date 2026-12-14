using System;
using TMPro;
using UnityEngine;

public class AnimalUnlockButton : Clickable
{
    protected override int DefaultPriority => 1;

    [SerializeField] private TweenAnimation _appearTween;
    [SerializeField] private TweenAnimation _disappearTween;
    [SerializeField] private TextMeshProUGUI _starCostDisplayText;
    [SerializeField] private int _starCost;

    private event Action UnlockEvent;
    private IInventory _inventory;
    private IAudio _audio;

    private void Start()
    {
        ServiceLocator.TryGet(out _inventory);
        ServiceLocator.TryGet(out _audio);
        _starCostDisplayText.SetText(_starCost.ToString());
    }

    public void DisplayUnlockButton(Action successCallback)
    {
        _audio?.Play(SoundType.APPEAR);
        _appearTween.SetValue(Vector3.zero).Play();
        UnlockEvent += successCallback;
    }

    public override void Click()
    {
        if (!_inventory.Use(CollectableType.STAR, _starCost)) return;

        _audio?.Play(SoundType.SUCCESS);
        _disappearTween.Play().AddFinishCallBack(CallUnlockEvent);
    }

    private void CallUnlockEvent() => UnlockEvent?.Invoke();
}
