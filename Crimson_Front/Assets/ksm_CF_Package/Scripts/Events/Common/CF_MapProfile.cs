using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "CF/MapProfile", fileName = "NewMapProfile")]
public class CF_MapProfile : ScriptableObject {
    public List<HazardEventDef> preconfiguredEvents = new();
}
