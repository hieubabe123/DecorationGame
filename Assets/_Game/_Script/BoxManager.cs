using System.Linq;
using UnityEngine;

public class BoxManager : MonoBehaviour
{
    [SerializeField] private BoxData boxData;
    private BoxAnimController boxAnimController;

    private bool _isOpened = false;
    private bool _isAnimating = false;

    private void Awake()
    {
        boxAnimController = GetComponent<BoxAnimController>();
    }
    public void Interact()
    {
        if (_isOpened || _isAnimating) return;

        if (boxAnimController == null)
        {
            Debug.LogError($"[BoxManager] boxAnimController chưa được gán trên {gameObject.name}.");
            return;
        }

        _isAnimating = true;

        // Gọi BoxAnimController để phát anim, truyền callback khi anim xong
        boxAnimController.InteractBoxAnim(OnOpenComplete);
    }

    private void OnOpenComplete()
    {
        _isOpened = true;
        _isAnimating = false;

        SpawnFurniture();
    }

    public async void SpawnFurniture()
    {
        if (!boxData || boxData.boxContents.Count == 0)
        {
            Debug.LogError("BoxData is null or empty.");
            return;
        }

        // Lấy món đồ đầu tiên trong hộp ra
        var firstItem = boxData.boxContents[0];
        if (firstItem == null || !firstItem.prefabReference.RuntimeKeyIsValid())
        {
            Debug.LogError("Prefab reference is not set properly.");
            return;
        }

        // TODO: Instantiate item từ Addressable prefabReference
        // Addressables.InstantiateAsync(firstItem.prefabReference, spawnPoint.position, Quaternion.identity);
    }
}
