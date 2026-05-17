using UnityEngine;
using UnityEditor;

public class BatchPrefabUpdater : MonoBehaviour
{
    [MenuItem("Tools/Update All Prefabs From Bed 3")]
    public static void Run()
    {
        GameObject bed3 = GameObject.Find("Bed 3");
        if (bed3 == null)
        {
            Debug.LogError("Could not find 'Bed 3' in the scene.");
            return;
        }

        int layer = bed3.layer;
        
        var sourceCtrl = bed3.GetComponent<FurnitureController>();
        if (sourceCtrl == null)
        {
            Debug.LogError("Bed 3 does not have a FurnitureController.");
            return;
        }

        var sourceVisuals = bed3.GetComponent<FurnitureVisuals>();
        if (sourceVisuals == null)
        {
            Debug.LogError("Bed 3 does not have a FurnitureVisuals.");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new string[] { "Assets/_Game/Prefabs" });
        if (guids.Length == 0)
        {
            Debug.LogWarning("No prefabs found in Assets/_Game/Prefabs.");
            return;
        }

        int count = 0;
        try
        {
            AssetDatabase.StartAssetEditing();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                GameObject assetRoot = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (assetRoot == null) continue;
                
                // Chỉ áp dụng cho các prefab nội thất (đã có sẵn FurnitureController hoặc có Collider)
                if (assetRoot.GetComponent<Collider>() == null && assetRoot.GetComponentInChildren<Collider>() == null && assetRoot.GetComponent<FurnitureController>() == null)
                {
                    continue; 
                }

                using (var editScope = new PrefabUtility.EditPrefabContentsScope(path))
                {
                    GameObject prefabRoot = editScope.prefabContentsRoot;

                    prefabRoot.layer = layer;

                    Rigidbody rb = prefabRoot.GetComponent<Rigidbody>();
                    if (rb == null)
                    {
                        rb = prefabRoot.AddComponent<Rigidbody>();
                        rb.isKinematic = true;
                    }
                    
                    var targetCtrl = prefabRoot.GetComponent<FurnitureController>();
                    if (targetCtrl == null)
                        targetCtrl = prefabRoot.AddComponent<FurnitureController>();

                    var targetVisuals = prefabRoot.GetComponent<FurnitureVisuals>();
                    if (targetVisuals == null)
                        targetVisuals = prefabRoot.AddComponent<FurnitureVisuals>();

                    // Dùng CopySerialized sẽ an toàn hơn nhiều so với việc loop qua từng property
                    EditorUtility.CopySerialized(sourceCtrl, targetCtrl);
                    EditorUtility.CopySerialized(sourceVisuals, targetVisuals);

                    count++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        Debug.Log($"Successfully updated {count} prefabs with layer and component values from Bed 3.");
    }
}
