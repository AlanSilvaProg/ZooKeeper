using UnityEngine;

public abstract class Service : MonoBehaviour, IService
{
    protected virtual void Awake() => DoRegistry();

    public abstract void DoRegistry();
}
