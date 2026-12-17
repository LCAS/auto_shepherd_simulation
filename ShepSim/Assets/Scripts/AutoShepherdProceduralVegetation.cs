using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AutoShepherd
{
    public sealed class AutoShepherdProceduralVegetation : MonoBehaviour
    {
        [Header("Assets")]
        [SerializeField] private AutoShepherdVegetationCatalogue catalogue;
        [SerializeField] private Transform vegetationRoot;

        [Header("Generation bounds")]
        [SerializeField, Min(5f)] private float outerDistance = 48f;
        [SerializeField, Min(0f)] private float treeFenceClearance = 4f;
        [SerializeField, Min(0f)] private float bushFenceClearance = 2f;
        [SerializeField, Min(1)] private int randomSeed = 731;

        [Header("Tree distribution")]
        [SerializeField, Min(0.5f)] private float treeCandidateSpacing = 4.2f;
        [SerializeField, Range(0f, 1f)] private float treeMinimumDensity = 0.14f;
        [SerializeField, Range(0f, 1f)] private float treeMaximumDensity = 0.78f;
        [SerializeField, Min(0.001f)] private float treePatchFrequency = 0.035f;
        [SerializeField, Min(0)] private int maximumTrees = 220;
        [SerializeField, Range(0.75f, 1.35f)] private Vector2 treeScaleRange = new Vector2(0.75f, 1.35f);

        [Header("Bush distribution")]
        [SerializeField, Min(0.5f)] private float bushCandidateSpacing = 2.3f;
        [SerializeField, Range(0f, 1f)] private float bushMinimumDensity = 0.08f;
        [SerializeField, Range(0f, 1f)] private float bushMaximumDensity = 0.62f;
        [SerializeField, Min(0.001f)] private float bushPatchFrequency = 0.065f;
        [SerializeField, Min(0)] private int maximumBushes = 360;
        [SerializeField, Range(0.6f, 1.4f)] private Vector2 bushScaleRange = new Vector2(0.6f, 1.4f);

        [Header("Performance")]
        [SerializeField, Min(1)] private int instancesPerFrame = 16;
        [SerializeField] private LayerMask terrainLayerMask = ~0;

        private readonly List<Collider> _fenceColliders = new List<Collider>(512);
        private readonly List<Vector3> _treePositions = new List<Vector3>(256);
        private readonly List<Vector3> _bushPositions = new List<Vector3>(400);
        private readonly RaycastHit[] _terrainHits = new RaycastHit[16];
        private Coroutine _generationRoutine;
        private System.Random _random;
        private Material _fallbackTreeMaterial;
        private Material _fallbackBushMaterial;

        public void Configure(AutoShepherdVegetationCatalogue vegetationCatalogue, Collider terrainCollider)
        {
            catalogue = vegetationCatalogue;
            if (terrainCollider != null)
            {
                terrainColliderReference = terrainCollider;
            }
        }

        [SerializeField] private Collider terrainColliderReference;

        public void GenerateAroundField(FenceManager fenceManager)
        {
            if (fenceManager == null || !fenceManager.TryGetBoundaryWorldPoints(out List<Vector3> boundary) || boundary.Count < 3)
            {
                Debug.LogWarning("[AutoShepherd][Environment][Vegetation] Field boundary is unavailable; vegetation generation skipped.", this);
                return;
            }

            if (_generationRoutine != null)
            {
                StopCoroutine(_generationRoutine);
            }

            Transform root = EnsureVegetationRoot();
            ClearGeneratedChildren(root);
            fenceManager.GetPhysicalFenceColliders(_fenceColliders, gameObject.layer);
            if (terrainColliderReference == null)
            {
                terrainColliderReference = fenceManager.surfaceCollider;
            }

            _treePositions.Clear();
            _bushPositions.Clear();
            _random = new System.Random(randomSeed);
            BuildCandidates(boundary, _treePositions, maximumTrees, treeCandidateSpacing,
                treeMinimumDensity, treeMaximumDensity, treePatchFrequency, treeFenceClearance, 3.5f, null, 0f, randomSeed);
            BuildCandidates(boundary, _bushPositions, maximumBushes, bushCandidateSpacing,
                bushMinimumDensity, bushMaximumDensity, bushPatchFrequency, bushFenceClearance, 1.2f, _treePositions, 0.9f, randomSeed + 7919);
            _generationRoutine = StartCoroutine(SpawnBatches(root));
        }

        private Transform EnsureVegetationRoot()
        {
            if (vegetationRoot != null)
            {
                return vegetationRoot;
            }

            Transform environment = transform.root.Find("Environment");
            if (environment == null)
            {
                GameObject environmentObject = new GameObject("Environment");
                environment = environmentObject.transform;
            }

            Transform existing = environment.Find("ProceduralVegetation");
            if (existing != null)
            {
                vegetationRoot = existing;
                return vegetationRoot;
            }

            GameObject root = new GameObject("ProceduralVegetation");
            root.transform.SetParent(environment, false);
            vegetationRoot = root.transform;
            return vegetationRoot;
        }

        private static void ClearGeneratedChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        private void BuildCandidates(
            IList<Vector3> boundary,
            List<Vector3> output,
            int maximumCount,
            float spacing,
            float minimumDensity,
            float maximumDensity,
            float patchFrequency,
            float fenceClearance,
            float vegetationRadius,
            IList<Vector3> avoidPositions,
            float interspeciesClearance,
            int seed)
        {
            if (maximumCount <= 0)
            {
                return;
            }

            Bounds bounds = new Bounds(boundary[0], Vector3.zero);
            float baseY = 0f;
            for (int i = 0; i < boundary.Count; i++)
            {
                bounds.Encapsulate(boundary[i]);
                baseY += boundary[i].y;
            }
            baseY /= boundary.Count;
            bounds.Expand(new Vector3(outerDistance * 2f, 0f, outerDistance * 2f));

            float step = Mathf.Max(0.5f, spacing);
            int columns = Mathf.CeilToInt(bounds.size.x / step);
            int rows = Mathf.CeilToInt(bounds.size.z / step);
            System.Random random = new System.Random(seed);
            Dictionary<Vector2Int, List<Vector2>> spatialBins = new Dictionary<Vector2Int, List<Vector2>>();
            float minimumSpacing = spacing * 0.72f;
            float minimumSpacingSquared = minimumSpacing * minimumSpacing;

            for (int row = 0; row < rows && output.Count < maximumCount; row++)
            {
                for (int column = 0; column < columns && output.Count < maximumCount; column++)
                {
                    float x = bounds.min.x + (column + (float)random.NextDouble()) * step;
                    float z = bounds.min.z + (row + (float)random.NextDouble()) * step;
                    Vector2 candidate = new Vector2(x, z);
                    float distanceToField = DistanceToPolygon(candidate, boundary);
                    if (PointInPolygon(candidate, boundary) || distanceToField < fenceClearance + vegetationRadius ||
                        distanceToField > outerDistance)
                    {
                        continue;
                    }

                    float noise = Mathf.PerlinNoise(
                        (x + seed * 0.173f) * patchFrequency,
                        (z - seed * 0.097f) * patchFrequency);
                    float density = Mathf.Lerp(minimumDensity, maximumDensity, noise);
                    if ((float)random.NextDouble() > density || IsTooCloseToFence(candidate, fenceClearance + vegetationRadius) ||
                        IsTooCloseToPositions(candidate, avoidPositions, interspeciesClearance))
                    {
                        continue;
                    }

                    Vector2Int bin = new Vector2Int(
                        Mathf.FloorToInt(x / minimumSpacing),
                        Mathf.FloorToInt(z / minimumSpacing));
                    bool tooClose = false;
                    for (int binX = -1; binX <= 1 && !tooClose; binX++)
                    {
                        for (int binZ = -1; binZ <= 1 && !tooClose; binZ++)
                        {
                            if (!spatialBins.TryGetValue(bin + new Vector2Int(binX, binZ), out List<Vector2> nearby))
                            {
                                continue;
                            }
                            for (int i = 0; i < nearby.Count; i++)
                            {
                                if ((nearby[i] - candidate).sqrMagnitude < minimumSpacingSquared)
                                {
                                    tooClose = true;
                                    break;
                                }
                            }
                        }
                    }
                    if (tooClose)
                    {
                        continue;
                    }

                    if (!spatialBins.TryGetValue(bin, out List<Vector2> binPoints))
                    {
                        binPoints = new List<Vector2>(4);
                        spatialBins.Add(bin, binPoints);
                    }
                    binPoints.Add(candidate);
                    output.Add(new Vector3(x, baseY, z));
                }
            }
        }

        private bool IsTooCloseToFence(Vector2 point, float clearance)
        {
            Vector3 worldPoint = new Vector3(point.x, 0f, point.y);
            float clearanceSquared = clearance * clearance;
            for (int i = 0; i < _fenceColliders.Count; i++)
            {
                Collider fence = _fenceColliders[i];
                if (fence == null || !fence.enabled || !fence.gameObject.activeInHierarchy)
                {
                    continue;
                }
                MeshCollider meshCollider = fence as MeshCollider;
                Vector3 closest = meshCollider != null && !meshCollider.convex
                    ? fence.ClosestPointOnBounds(worldPoint)
                    : fence.ClosestPoint(worldPoint);
                float dx = closest.x - point.x;
                float dz = closest.z - point.y;
                if (dx * dx + dz * dz < clearanceSquared)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsTooCloseToPositions(Vector2 point, IList<Vector3> positions, float clearance)
        {
            if (positions == null || clearance <= 0f)
            {
                return false;
            }
            float clearanceSquared = clearance * clearance;
            for (int i = 0; i < positions.Count; i++)
            {
                float dx = positions[i].x - point.x;
                float dz = positions[i].z - point.y;
                if (dx * dx + dz * dz < clearanceSquared)
                {
                    return true;
                }
            }
            return false;
        }

        private IEnumerator SpawnBatches(Transform root)
        {
            Transform trees = CreateChildRoot(root, "Trees");
            Transform bushes = CreateChildRoot(root, "Bushes");
            int spawnedThisFrame = 0;
            int spawnedTrees = 0;
            int spawnedBushes = 0;
            int groundProjectionMisses = 0;
            for (int i = 0; i < _treePositions.Count; i++)
            {
                if (SpawnVegetation(trees, _treePositions[i], catalogue != null ? catalogue.TreePrefabs : null, true))
                {
                    spawnedTrees++;
                }
                else
                {
                    groundProjectionMisses++;
                }
                if (++spawnedThisFrame >= Mathf.Max(1, instancesPerFrame))
                {
                    spawnedThisFrame = 0;
                    yield return null;
                }
            }
            for (int i = 0; i < _bushPositions.Count; i++)
            {
                if (SpawnVegetation(bushes, _bushPositions[i], catalogue != null ? catalogue.BushPrefabs : null, false))
                {
                    spawnedBushes++;
                }
                else
                {
                    groundProjectionMisses++;
                }
                if (++spawnedThisFrame >= Mathf.Max(1, instancesPerFrame))
                {
                    spawnedThisFrame = 0;
                    yield return null;
                }
            }
            _generationRoutine = null;
            Debug.Log(
                $"[AutoShepherd][Environment][Vegetation] candidates=trees:{_treePositions.Count},bushes:{_bushPositions.Count}; " +
                $"spawned=trees:{spawnedTrees},bushes:{spawnedBushes}; groundProjectionMisses={groundProjectionMisses}; seed={randomSeed}.", this);
        }

        private bool SpawnVegetation(Transform parent, Vector3 planarPosition, GameObject[] prefabs, bool isTree)
        {
            if (!TrySampleGround(planarPosition, out Vector3 position))
            {
                return false;
            }

            GameObject prefab = ChoosePrefab(prefabs);
            GameObject instance = prefab != null
                ? Instantiate(prefab, position, Quaternion.identity, parent)
                : CreateFallback(isTree, parent, position);
            float scale = isTree
                ? Mathf.Lerp(treeScaleRange.x, treeScaleRange.y, (float)_random.NextDouble())
                : Mathf.Lerp(bushScaleRange.x, bushScaleRange.y, (float)_random.NextDouble());
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, RandomYaw(), 0f));
            instance.transform.localScale *= scale;
            DisablePhysicsAndEnableInstancing(instance);
            return true;
        }

        private float RandomYaw()
        {
            return (float)_random.NextDouble() * 360f;
        }

        private GameObject ChoosePrefab(GameObject[] prefabs)
        {
            if (prefabs == null || prefabs.Length == 0)
            {
                return null;
            }
            return prefabs[_random.Next(prefabs.Length)];
        }

        private GameObject CreateFallback(bool isTree, Transform parent, Vector3 position)
        {
            GameObject root = new GameObject(isTree ? "PlaceholderTree_Runtime" : "PlaceholderBush_Runtime");
            root.transform.SetParent(parent, true);
            root.transform.position = position;
            if (isTree)
            {
                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Trunk";
                trunk.transform.SetParent(root.transform, false);
                trunk.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                trunk.transform.localScale = new Vector3(0.32f, 1.15f, 0.32f);
                ApplyFallbackMaterial(trunk, true);
                GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                canopy.name = "Canopy";
                canopy.transform.SetParent(root.transform, false);
                canopy.transform.localPosition = new Vector3(0f, 2.7f, 0f);
                canopy.transform.localScale = new Vector3(2.2f, 2.4f, 2.2f);
                ApplyFallbackMaterial(canopy, false);
            }
            else
            {
                GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                canopy.name = "Canopy";
                canopy.transform.SetParent(root.transform, false);
                canopy.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                canopy.transform.localScale = new Vector3(1.7f, 0.95f, 1.45f);
                ApplyFallbackMaterial(canopy, false);
            }
            return root;
        }

        private void ApplyFallbackMaterial(GameObject primitive, bool trunk)
        {
            Collider collider = primitive.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            Renderer renderer = primitive.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = trunk ? GetFallbackTreeMaterial() : GetFallbackBushMaterial();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private Material GetFallbackTreeMaterial()
        {
            if (_fallbackTreeMaterial == null)
            {
                _fallbackTreeMaterial = CreateFallbackMaterial("AutoShepherd Placeholder Bark", new Color(0.29f, 0.2f, 0.12f));
            }
            return _fallbackTreeMaterial;
        }

        private Material GetFallbackBushMaterial()
        {
            if (_fallbackBushMaterial == null)
            {
                _fallbackBushMaterial = CreateFallbackMaterial("AutoShepherd Placeholder Foliage", new Color(0.2f, 0.38f, 0.2f));
            }
            return _fallbackBushMaterial;
        }

        private static Material CreateFallbackMaterial(string materialName, Color materialColor)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material material = new Material(shader) { name = materialName, color = materialColor, enableInstancing = true };
            return material;
        }

        private bool TrySampleGround(Vector3 planarPosition, out Vector3 position)
        {
            position = planarPosition;
            Vector3 origin = planarPosition + Vector3.up * 250f;
            Ray ray = new Ray(origin, Vector3.down);
            if (terrainColliderReference != null && terrainColliderReference.Raycast(ray, out RaycastHit terrainHit, 500f))
            {
                position.y = terrainHit.point.y;
                return true;
            }

            int hitCount = Physics.RaycastNonAlloc(ray, _terrainHits, 500f, terrainLayerMask, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider collider = _terrainHits[i].collider;
                if (collider == null || _fenceColliders.Contains(collider) || _terrainHits[i].distance >= closest)
                {
                    continue;
                }
                closest = _terrainHits[i].distance;
                position.y = _terrainHits[i].point.y;
                found = true;
            }
            return found;
        }

        private static Transform CreateChildRoot(Transform parent, string childName)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private static void DisablePhysicsAndEnableInstancing(GameObject instance)
        {
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Material[] materials = renderers[i].sharedMaterials;
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    if (materials[materialIndex] != null)
                    {
                        materials[materialIndex].enableInstancing = true;
                    }
                }
            }
        }

        private static bool PointInPolygon(Vector2 point, IList<Vector3> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = new Vector2(polygon[i].x, polygon[i].z);
                Vector2 b = new Vector2(polygon[j].x, polygon[j].z);
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static float DistanceToPolygon(Vector2 point, IList<Vector3> polygon)
        {
            float minimumSquared = float.PositiveInfinity;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 start = new Vector2(polygon[i].x, polygon[i].z);
                Vector3 nextPoint = polygon[(i + 1) % polygon.Count];
                Vector2 end = new Vector2(nextPoint.x, nextPoint.z);
                Vector2 segment = end - start;
                float t = segment.sqrMagnitude > 0.000001f
                    ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude)
                    : 0f;
                minimumSquared = Mathf.Min(minimumSquared, (point - (start + segment * t)).sqrMagnitude);
            }
            return Mathf.Sqrt(minimumSquared);
        }
    }
}