using System;
using UnityEngine;

public class RevealSystem : MonoBehaviour
{
    [SerializeField] private TweenAnimation[] _revealTween;

    public void RevealSequence(Action finishCallback = null)
    {
        TweenAnimation longest = null;

        foreach (var tween in _revealTween) 
        {
            tween.SetValue(Vector3.zero).Play();

            if (longest == null || tween.TotalTime > longest.TotalTime) longest = tween;
        }

        if (longest == null)
        {
            finishCallback?.Invoke();
            return;
        }

        if (finishCallback != null) longest.AddFinishCallBack(finishCallback);
    }
}
