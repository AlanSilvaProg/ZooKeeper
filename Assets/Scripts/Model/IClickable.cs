using UnityEngine;

interface IClickable
{
    bool IsVisible { get; }
    bool CheckBounds(Ray ray, out float distance);
    void Click();
}
