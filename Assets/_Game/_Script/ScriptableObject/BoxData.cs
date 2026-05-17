using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BoxData", menuName = "Data/BoxData", order = 1)]
public class BoxData : ScriptableObject
{
    public int level;
    public List<FurnitureData> boxContents;
}


