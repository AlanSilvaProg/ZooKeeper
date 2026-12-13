using UnityEngine;

interface ICollectFlyEffect
{
    void Play(Vector3 worldPosition, CollectableType type, int amount);
}
