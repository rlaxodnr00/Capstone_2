#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace CrimsonFront.Obstacles
{
    [CustomEditor(typeof(ObstacleSpawner))]
    public class ObstacleSpawnerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            var spawner = (ObstacleSpawner)target;
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn Now"))
            {
                spawner.SpawnNow();
            }
            if (GUILayout.Button("Clear Obstacles"))
            {
                spawner.ClearObstacles();
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
#endif