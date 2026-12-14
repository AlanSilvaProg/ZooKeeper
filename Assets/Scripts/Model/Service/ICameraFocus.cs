using System;
using UnityEngine;

interface ICameraFocus
{
    bool IsCinematic { get; }

    void FocusOn(Vector3 worldPosition);
    float GetFocusX(Vector3 worldPosition);
    void PlayFocusCinematic(Bounds bounds, float revealDuration, Action onComplete = null);
}
