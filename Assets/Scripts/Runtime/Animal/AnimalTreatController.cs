using System;
using System.Collections.Generic;
using UnityEngine;

public class AnimalTreatController : Service, IUnlockedAnimals
{
    [SerializeField] private Animal[] _animals;
    [SerializeField] private AnimalUnlockButton[] _unlockButtonDisplayTween;

    private readonly List<Animal> _unlocked = new List<Animal>();

    private int _currentAnimalIndex;

    public IReadOnlyList<Animal> Unlocked => _unlocked;

    public override void DoRegistry() => ServiceLocator.Register<IUnlockedAnimals>(this);

    private void OnDestroy() => ServiceLocator.Unregister<IUnlockedAnimals>(this);

    private void Start()
    {
        if (_animals == null || _animals.Length == 0) 
            throw new MissingReferenceException($"No animals was found as hierarchy children of the object: {name}");

        _currentAnimalIndex = 0;

        for (int i = 0; i < _animals.Length; i++)
        {
            _animals[i].EnableState(false);
        }

        _animals[_currentAnimalIndex].EnableState(true, true);
        _unlocked.Add(_animals[_currentAnimalIndex]);
        _animals[_currentAnimalIndex].TreatFinished += CurrentAnimalTreatFinished;
    }

    private void CurrentAnimalTreatFinished()
    {
        _animals[_currentAnimalIndex].TreatFinished -= CurrentAnimalTreatFinished;
        _currentAnimalIndex++;

        if (_currentAnimalIndex >= _animals.Length) return;

        _unlockButtonDisplayTween[_currentAnimalIndex].DisplayUnlockButton(NextAnimalUnlocked);
    }

    private void NextAnimalUnlocked()
    {
        Animal animal = _animals[_currentAnimalIndex];
        bool last = _currentAnimalIndex == _animals.Length - 1;

        animal.TreatFinished += CurrentAnimalTreatFinished;
        animal.EnableState(true);
        _unlocked.Add(animal);

        if (animal.TryGetFocusBounds(out Bounds bounds) && ServiceLocator.TryGet(out ICameraFocus focus))
        {
            focus.PlayFocusCinematic(bounds, animal.RevealDuration, last ? ShowCallToAction : (Action)null);
            return;
        }

        if (last) ShowCallToAction();
    }

    private void ShowCallToAction()
    {
        if (ServiceLocator.TryGet(out ICallToAction callToAction)) callToAction.Show();
    }
}
