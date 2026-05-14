using UnityEngine;
using UnityEngine.AddressableAssets;


[CreateAssetMenu(fileName = "FurnitureData", menuName = "FurnitureData", order = 0)]
public class FurnitureData : ScriptableObject
{
    public int id;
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
