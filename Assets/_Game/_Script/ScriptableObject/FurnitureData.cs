using UnityEngine;
using UnityEngine.AddressableAssets;


[CreateAssetMenu(fileName = "FurnitureData", menuName = "Data/FurnitureData", order = 0)]
public class FurnitureData : ScriptableObject
{
    public string id;
    public string furnitureName;
    public PlacementType type;
    public AssetReferenceGameObject prefabReference;
}

public enum PlacementType
{
    Floor,
    Wall,
    Ceiling,
    TableTop,
}
