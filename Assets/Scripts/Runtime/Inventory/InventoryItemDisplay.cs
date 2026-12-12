using TMPro;
using UnityEngine;

public class InventoryItemDisplay : MonoBehaviour
{
    [SerializeField] private CollectableType _type;
    [SerializeField] private TextMeshProUGUI _amountTxt;

    private IInventory _inventory;

    private void Start()
    {
        _inventory = ServiceLocator.Get<IInventory>();

        _inventory.InventoryUpdate += InventoryUpdated;
        InventoryUpdated();
    }

    private void InventoryUpdated() => _amountTxt.text = _inventory.GetAmount(_type).ToString();
}
