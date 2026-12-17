using UnityEngine;

#if UNITY_EDITOR
using System;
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
        [SerializeField] private GameObject[] grassPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] rockPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] litterPrefabs = new GameObject[0];

        public GameObject[] TreePrefabs => treePrefabs;
        public GameObject[] BushPrefabs => bushPrefabs;
        public GameObject[] GrassPrefabs => grassPrefabs;
        public GameObject[] RockPrefabs => rockPrefabs;
        public GameObject[] LitterPrefabs => litterPrefabs;

#if UNITY_EDITOR
        private const string LowPolyTreeFolder = "Assets/Environment Setting/BrokenVector/LowPolyTreePack/Prefabs";
        private const string HappyTreesFolder = "Assets/Environment Setting/Happy Little Trees - Free nature pack by Nebula/Prefabs";

        private void OnValidate()
        {
            RefreshFromAssetFolders();
        }

        public void RefreshFromAssetFolders()
        {
            treePrefabs = LoadPrefabs(GetTreePrefabPaths());
            bushPrefabs = LoadPrefabs(
                $"{HappyTreesFolder}/Trees/Bush/Bush_001.prefab",
                $"{HappyTreesFolder}/Trees/Bush/BushDead.prefab");
            grassPrefabs = LoadPrefabs(
                $"{HappyTreesFolder}/Foilage/Grass/Grass_010.prefab",
                $"{HappyTreesFolder}/Foilage/Grass/Grass_012.prefab",
                $"{HappyTreesFolder}/Foilage/Grass/Grass_016.prefab");
            rockPrefabs = LoadPrefabs(
                $"{HappyTreesFolder}/Rocks/Rock_002.prefab",
                $"{HappyTreesFolder}/Rocks/Rock_004.prefab",
                $"{HappyTreesFolder}/Rocks/Rock_005.prefab",
                $"{HappyTreesFolder}/Rocks/Rock_013.prefab");
            litterPrefabs = LoadPrefabs(
                $"{HappyTreesFolder}/Trees/Ash/AshStump.prefab",
                $"{HappyTreesFolder}/Trees/Bush/BushStump.prefab",
                $"{HappyTreesFolder}/Trees/Oak/OakStump_003.prefab",
                $"{HappyTreesFolder}/Trees/Ash/AshClutter_002.prefab",
                $"{HappyTreesFolder}/Trees/Bush/BushClutter.prefab",
                $"{HappyTreesFolder}/Trees/Oak/OakClutter.prefab",
                $"{HappyTreesFolder}/Trees/Spruce/SpruceClutter_009.prefab");
            EditorUtility.SetDirty(this);
        }

        private static string[] GetTreePrefabPaths()
        {
            List<string> paths = new List<string>(32);
            AddLowPolyTreeVariants(paths, 0, 5, 6);
            for (int type = 1; type <= 4; type++)
            {
                AddLowPolyTreeVariants(paths, type, 1, 5);
            }
            AddLowPolyTreeVariants(paths, 5, 1, 4);
            paths.Add($"{HappyTreesFolder}/Trees/Ash/Ash.prefab");
            paths.Add($"{HappyTreesFolder}/Trees/Ash/AshDead.prefab");
            paths.Add($"{HappyTreesFolder}/Trees/Oak/Oak.prefab");
            paths.Add($"{HappyTreesFolder}/Trees/Oak/OakDead_006.prefab");
            paths.Add($"{HappyTreesFolder}/Trees/Sapling/Sapling.prefab");
            paths.Add($"{HappyTreesFolder}/Trees/Sapling/Sapling_003.prefab");
            return paths.ToArray();
        }

        private static void AddLowPolyTreeVariants(List<string> paths, int type, int firstVariant, int lastVariant)
        {
            for (int variant = firstVariant; variant <= lastVariant; variant++)
            {
                paths.Add($"{LowPolyTreeFolder}/Tree Type{type} {variant:D2}.prefab");
            }
        }

        private static GameObject[] LoadPrefabs(params string[] paths)
        {
            List<GameObject> prefabs = new List<GameObject>(paths.Length);
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab != null)
                {
                    prefabs.Add(prefab);
                }
                else
                {
                    Debug.LogWarning($"[AutoShepherd][Environment][Vegetation] Prefab was not found: {paths[i]}");
                }
            }
            return prefabs.ToArray();
        }
#endif
    }
}