using UnityEngine;

interface IClickable
{
    int Priority { get; }
    bool IsVisible { get; }
    bool CheckBounds(Ray ray, out float distance);
    bool TryGetScreenRect(Camera camera, out Rect rect);
    void Click();
}
