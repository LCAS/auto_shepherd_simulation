using UnityEngine;

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
#endif

namespace AutoShepherd
{
    [CreateAssetMenu(fileName = "AutoShepherdVegetationCatalogue", menuName = "AutoShepherd/Vegetation Catalogue")]
    public sealed class AutoShepherdVegetationCatalogue : ScriptableObject
    {
        [SerializeField] private GameObject[] treePrefabs = new GameObject[0];
        [SerializeField] private GameObject[] bushPrefabs = new GameObject[0];

        public GameObject[] TreePrefabs => treePrefabs;
        public GameObject[] BushPrefabs => bushPrefabs;

#if UNITY_EDITOR
        private void OnValidate()
        {
            RefreshFromAssetFolders();
        }

        public void RefreshFromAssetFolders()
        {
            treePrefabs = FindPrefabs("Assets/Trees");
            bushPrefabs = FindPrefabs("Assets/Bushes");
            EditorUtility.SetDirty(this);
        }

        private static GameObject[] FindPrefabs(string folder)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
            List<GameObject> prefabs = new List<GameObject>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                {
                    prefabs.Add(prefab);
                }
            }
            return prefabs.ToArray();
        }
#endif
    }
}