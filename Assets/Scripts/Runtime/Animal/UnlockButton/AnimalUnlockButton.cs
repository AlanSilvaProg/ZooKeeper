using System;
using TMPro;
using UnityEngine;

public class AnimalUnlockButton : Clickable
{
    [SerializeField] private TweenAnimation _appearTween;
    [SerializeField] private TweenAnimation _disappearTween;
    [SerializeField] private TextMeshProUGUI _starCostDisplayText;
    [SerializeField] private int _starCost;

    private event Action UnlockEvent;
    private IInventory _inventory;

    private void Start()
    {
        ServiceLocator.TryGet(out _inventory);
        _starCostDisplayText.SetText(_starCost.ToString());
    }

    public void DisplayUnlockButton(Action successCallback)
    {
        _appearTween.SetValue(Vector3.zero).Play();
        UnlockEvent += successCallback;
    }

    public override void Click()
    {
        if (!_inventory.Use(CollectableType.STAR, _starCost)) return;

        _disappearTween.Play().AddFinishCallBack(CallUnlockEvent);
    }

    private void CallUnlockEvent() => UnlockEvent?.Invoke();
}
