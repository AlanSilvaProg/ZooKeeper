using UnityEngine;

interface IOffscreenIndicators
{
    bool TryGetStationIndicator(out Rect screenRect, out float side);
    bool TryGetAnimalIndicator(Animal animal, out Rect screenRect, out float side);
}
