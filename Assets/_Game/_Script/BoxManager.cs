using System.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using System.Threading.Tasks;

public class BoxManager : MonoBehaviour
{
    [SerializeField] private BoxData boxData;
    [Tooltip("Vị trí để đồ vật xuất hiện sau khi mở hộp (nếu bỏ trống sẽ lấy vị trí của hộp)")]
    [SerializeField] private Transform spawnPoint;

    private BoxAnimController boxAnimController;
    private int furnitureCount = 0;
    private bool canSpawn = true;
    private bool _isOpened = false;
    private bool _isAnimating = false;

    private void Awake()
    {
        boxAnimController = GetComponent<BoxAnimController>();
    }
    public void Interact()
    {
        if (_isAnimating) return;

        // Nếu hộp đã mở rồi thì spawn luôn đồ vật mới (không chạy anim mở hộp nữa)
        if (_isOpened)
        {
            SpawnFurniture();
            return;
        }

        if (boxAnimController == null)
        {
            Debug.LogError($"[BoxManager] boxAnimController chưa được gán trên {gameObject.name}.");
            return;
        }

        _isAnimating = true;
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
        if (!canSpawn)
            return; 
        if (!boxData || boxData.boxContents.Count == 0)
        {
            Debug.LogError("BoxData is null or empty.");
            return;
        }

        // Lấy món đồ đầu tiên trong hộp ra
        var item = boxData.boxContents[furnitureCount];
        if (item == null || !item.prefabReference.RuntimeKeyIsValid())
        {
            Debug.LogError("Prefab reference is not set properly.");
            return;
        }

        Vector3 pos = spawnPoint != null ? spawnPoint.position : transform.position + Vector3.up * 0.5f;

        // Instantiate item từ Addressable prefabReference
        var handle = Addressables.InstantiateAsync(item.prefabReference, pos, Quaternion.identity);
        await handle.Task;

        if (handle.Status == UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded)
        {
            GameObject spawnedFurniture = handle.Result;
            Debug.Log($"[BoxManager] Đã spawn thành công: {spawnedFurniture.name}");

            var controller = spawnedFurniture.GetComponent<FurnitureController>();
            if (controller != null)
            {
                controller.SetFurnitureType(item.type);
            }

            // Tự động chuyển sang trạng thái cầm đồ vật
            if (FurniturePlacementSystem.Instance != null && InputManager.Instance != null)
            {
                InputManager.Instance.StartPlacingFurniture();
                FurniturePlacementSystem.Instance.StartPlacement(spawnedFurniture.transform);
            }

            furnitureCount++;
            if (furnitureCount >= boxData.boxContents.Count)
            {
                canSpawn = false;
                Debug.Log("[BoxManager] Hộp đã hết đồ!");
            }
        }
        else
        {
            Debug.LogError("[BoxManager] Lỗi khi spawn Furniture qua Addressables!");
        }
    }
}
