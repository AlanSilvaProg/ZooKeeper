using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventoryItemDisplay : MonoBehaviour
{
    [SerializeField] private CollectableType _type;
    [SerializeField] private TextMeshProUGUI _amountTxt;
    [SerializeField] private Image _icon;
    [SerializeField] private TweenAnimation _pulse;
    [SerializeField] private GameObject _fullBadge;
    [SerializeField] private TweenAnimation _fullBadgeShowTween;

    private IInventory _inventory;
    private Vector3 _restScale;
    private bool _isFull;

    public CollectableType Type => _type;
    public RectTransform Target => _icon != null ? _icon.rectTransform : null;
    public Sprite Sprite => _icon != null ? _icon.sprite : null;

    private void Awake()
    {
        if (_icon != null) _restScale = _icon.rectTransform.localScale;
    }

    private void Start()
    {
        _inventory = ServiceLocator.Get<IInventory>();

        _inventory.InventoryUpdate += InventoryUpdated;
        InventoryUpdated();
    }

    private void OnDestroy()
    {
        if (_inventory != null) _inventory.InventoryUpdate -= InventoryUpdated;
    }

    public void Hit()
    {
        if (_pulse == null) return;

        _pulse.Stop();
        _pulse.SetValue(_restScale);
        _pulse.Play();
    }

    private void InventoryUpdated()
    {
        _amountTxt.text = _inventory.GetAmount(_type).ToString();
        UpdateFullBadge();
    }

    private void UpdateFullBadge()
    {
        if (_fullBadge == null) return;

        bool full = _inventory.IsFull(_type);
        if (full == _isFull && _fullBadge.activeSelf == full) return;

        _isFull = full;
        _fullBadge.SetActive(full);
        if (!full || _fullBadgeShowTween == null) return;

        _fullBadgeShowTween.Stop();
        _fullBadgeShowTween.SetValue(Vector3.zero);
        _fullBadgeShowTween.Play();
    }
}
