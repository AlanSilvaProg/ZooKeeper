using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;

public class StoreLinkButton : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    [SerializeField] private string _url = "https://play.google.com/store/apps/dev?id=8119287488360456150";

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void ArmStoreLink(string url);
#endif

    public void OnPointerDown(PointerEventData eventData)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        ArmStoreLink(_url);
#endif
    }

    public void OnPointerClick(PointerEventData eventData)
    {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
        Application.OpenURL(_url);
#endif
    }
}
