using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AutoShepherd
{
    public sealed class AutoShepherdProceduralVegetation : MonoBehaviour
    {
        private readonly struct VegetationCandidate
        {
            public readonly Vector2 position;
            public readonly float distanceSquaredFromCenter;
            public readonly double tieBreak;

            public VegetationCandidate(Vector2 candidatePosition, float distanceSquared, double tieBreakValue)
            {
                position = candidatePosition;
                distanceSquaredFromCenter = distanceSquared;
                tieBreak = tieBreakValue;
            }
        }

        [Header("Assets")]
        [SerializeField] private AutoShepherdVegetationCatalogue catalogue;
        [SerializeField] private Transform vegetationRoot;

        [Header("Generation bounds")]
        [SerializeField, Min(5f)] private float outerDistance = 48f;
        [SerializeField, Min(0f)] private float treeFenceClearance = 4f;
        [SerializeField, Min(0f)] private float bushFenceClearance = 2f;
        [SerializeField, Min(1)] private int randomSeed = 731;

        [Header("Tree distribution")]
        [SerializeField, Min(0.5f)] private float treeCandidateSpacing = 1.4f;
        [SerializeField, Range(0f, 1f)] private float treeMinimumDensity = 0.35f;
        [SerializeField, Range(0f, 1f)] private float treeMaximumDensity = 0.9f;
        [SerializeField, Min(0.001f)] private float treePatchFrequency = 0.025f;
        [SerializeField, Min(0)] private int maximumTrees = 9000;
        [SerializeField, Min(0f)] private float treeMaximumRadialDistance = 96f;
        [SerializeField, Range(0.5f, 2f)] private Vector2 treeScaleRange = new Vector2(0.55f, 1.6f);

        [Header("Ground detail distribution")]
        [SerializeField, Min(0f)] private float groundDetailOutsideDistance = 14f;
        [SerializeField, Min(0.5f)] private float grassCandidateSpacing = 1.8f;
        [SerializeField, Range(0f, 1f)] private float grassMinimumDensity = 0.18f;
        [SerializeField, Range(0f, 1f)] private float grassMaximumDensity = 0.4f;
        [SerializeField, Min(0)] private int maximumGrass = 1600;
        [SerializeField, Range(0.5f, 2f)] private Vector2 grassScaleRange = new Vector2(0.7f, 1.2f);
        [SerializeField, Min(0.5f)] private float rockCandidateSpacing = 8f;
        [SerializeField, Range(0f, 1f)] private float rockMinimumDensity = 0.025f;
        [SerializeField, Range(0f, 1f)] private float rockMaximumDensity = 0.08f;
        [SerializeField, Min(0)] private int maximumRocks = 180;
        [SerializeField, Range(0.1f, 1f)] private Vector2 rockScaleRange = new Vector2(0.25f, 0.5f);
        [SerializeField, Min(0.5f)] private float litterCandidateSpacing = 6f;
        [SerializeField, Range(0f, 1f)] private float litterMinimumDensity = 0.04f;
        [SerializeField, Range(0f, 1f)] private float litterMaximumDensity = 0.12f;
        [SerializeField, Min(0)] private int maximumLitter = 220;
        [SerializeField, Range(0.1f, 2f)] private Vector2 litterScaleRange = new Vector2(0.55f, 1.1f);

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
        private readonly List<Vector3> _grassPositions = new List<Vector3>(1600);
        private readonly List<Vector3> _rockPositions = new List<Vector3>(180);
        private readonly List<Vector3> _litterPositions = new List<Vector3>(220);
        private readonly RaycastHit[] _terrainHits = new RaycastHit[16];
        private Coroutine _generationRoutine;
        private System.Random _random;
        private Material _fallbackTreeMaterial;
        private Material _fallbackBushMaterial;
        private bool _treeSpawnComplete = true;

        public bool IsTreeSpawnComplete => _treeSpawnComplete;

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
                _treeSpawnComplete = true;
                Debug.LogWarning("[AutoShepherd][Environment][Vegetation] Field boundary is unavailable; vegetation generation skipped.", this);
                return;
            }

            _treeSpawnComplete = false;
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
            _grassPositions.Clear();
            _rockPositions.Clear();
            _litterPositions.Clear();
            _random = new System.Random(randomSeed);
            BuildCandidates(boundary, _treePositions, maximumTrees, treeCandidateSpacing,
                treeMinimumDensity, treeMaximumDensity, treePatchFrequency, treeFenceClearance, 3.5f, null, 0f,
                randomSeed, treeMaximumRadialDistance, false, float.PositiveInfinity, true);
            BuildCandidates(boundary, _bushPositions, maximumBushes, bushCandidateSpacing,
                bushMinimumDensity, bushMaximumDensity, bushPatchFrequency, bushFenceClearance, 1.2f, _treePositions, 0.9f,
                randomSeed + 7919, float.PositiveInfinity, false, float.PositiveInfinity, false);
            BuildCandidates(boundary, _grassPositions, maximumGrass, grassCandidateSpacing,
                grassMinimumDensity, grassMaximumDensity, 0.12f, 0.1f, 0.05f, null, 0f,
                randomSeed + 15401, float.PositiveInfinity, true, groundDetailOutsideDistance, false);
            BuildCandidates(boundary, _rockPositions, maximumRocks, rockCandidateSpacing,
                rockMinimumDensity, rockMaximumDensity, 0.08f, 0.3f, 0.4f, null, 0f,
                randomSeed + 21911, float.PositiveInfinity, true, groundDetailOutsideDistance, false);
            BuildCandidates(boundary, _litterPositions, maximumLitter, litterCandidateSpacing,
                litterMinimumDensity, litterMaximumDensity, 0.1f, 0.2f, 0.2f, null, 0f,
                randomSeed + 28387, float.PositiveInfinity, true, groundDetailOutsideDistance, false);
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
            int seed,
            float maximumRadialDistance,
            bool includeFieldInterior,
            float maximumOutsideFieldDistance,
            bool prioritizeNearCenter)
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
            Bounds fieldBounds = bounds;
            Vector2 polygonCenter = GetPolygonCentroid(boundary);
            Bounds terrainBounds = terrainColliderReference != null ? terrainColliderReference.bounds : default;
            bool useTerrainBounds = terrainBounds.size.x > 0.01f && terrainBounds.size.z > 0.01f;
            if (useTerrainBounds)
            {
                bounds = new Bounds(
                    new Vector3(terrainBounds.center.x, baseY, terrainBounds.center.z),
                    new Vector3(terrainBounds.size.x, 0f, terrainBounds.size.z));
            }
            else
            {
                bounds.Expand(new Vector3(outerDistance * 2f, 0f, outerDistance * 2f));
            }

            float maximumFieldDistance = useTerrainBounds
                ? maximumOutsideFieldDistance
                : Mathf.Min(outerDistance, maximumOutsideFieldDistance);
            float minimumX = bounds.min.x;
            float maximumX = bounds.max.x;
            float minimumZ = bounds.min.z;
            float maximumZ = bounds.max.z;
            if (!float.IsPositiveInfinity(maximumFieldDistance))
            {
                minimumX = Mathf.Max(minimumX, fieldBounds.min.x - maximumFieldDistance);
                maximumX = Mathf.Min(maximumX, fieldBounds.max.x + maximumFieldDistance);
                minimumZ = Mathf.Max(minimumZ, fieldBounds.min.z - maximumFieldDistance);
                maximumZ = Mathf.Min(maximumZ, fieldBounds.max.z + maximumFieldDistance);
            }
            if (maximumRadialDistance > 0f && !float.IsPositiveInfinity(maximumRadialDistance))
            {
                minimumX = Mathf.Max(minimumX, polygonCenter.x - maximumRadialDistance);
                maximumX = Mathf.Min(maximumX, polygonCenter.x + maximumRadialDistance);
                minimumZ = Mathf.Max(minimumZ, polygonCenter.y - maximumRadialDistance);
                maximumZ = Mathf.Min(maximumZ, polygonCenter.y + maximumRadialDistance);
            }
            if (maximumX <= minimumX || maximumZ <= minimumZ) return;
            bounds = new Bounds(
                new Vector3((minimumX + maximumX) * 0.5f, baseY, (minimumZ + maximumZ) * 0.5f),
                new Vector3(maximumX - minimumX, 0f, maximumZ - minimumZ));

            float step = Mathf.Max(0.5f, spacing);
            int columns = Mathf.CeilToInt(bounds.size.x / step);
            int rows = Mathf.CeilToInt(bounds.size.z / step);
            System.Random random = new System.Random(seed);
            float sampleStepX = bounds.size.x / Mathf.Max(1, columns);
            float sampleStepZ = bounds.size.z / Mathf.Max(1, rows);
            float maximumRadialDistanceSquared = maximumRadialDistance > 0f
                ? maximumRadialDistance * maximumRadialDistance
                : float.PositiveInfinity;
            int candidateCapacity = (int)Mathf.Min((long)columns * rows, (long)maximumCount * 2L);
            List<VegetationCandidate> candidates = new List<VegetationCandidate>(candidateCapacity);

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    float x = bounds.min.x + (column + (float)random.NextDouble()) * sampleStepX;
                    float z = bounds.min.z + (row + (float)random.NextDouble()) * sampleStepZ;
                    Vector2 candidate = new Vector2(x, z);
                    float distanceSquared = (candidate - polygonCenter).sqrMagnitude;
                    if (distanceSquared > maximumRadialDistanceSquared) continue;
                    candidates.Add(new VegetationCandidate(candidate, distanceSquared, random.NextDouble()));
                }
            }

            if (prioritizeNearCenter)
            {
                candidates.Sort(CompareVegetationCandidates);
            }
            else
            {
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int swapIndex = random.Next(i + 1);
                    VegetationCandidate candidate = candidates[i];
                    candidates[i] = candidates[swapIndex];
                    candidates[swapIndex] = candidate;
                }
            }
            Dictionary<Vector2Int, List<Vector2>> spatialBins = new Dictionary<Vector2Int, List<Vector2>>();
            float minimumSpacing = spacing * 0.72f;
            float minimumSpacingSquared = minimumSpacing * minimumSpacing;
            for (int candidateIndex = 0; candidateIndex < candidates.Count && output.Count < maximumCount; candidateIndex++)
            {
                Vector2 candidate = candidates[candidateIndex].position;
                float x = candidate.x;
                float z = candidate.y;
                float distanceToField = DistanceToPolygon(candidate, boundary);
                bool insideField = PointInPolygon(candidate, boundary);
                if ((insideField && !includeFieldInterior) ||
                    (!insideField && distanceToField > maximumFieldDistance) ||
                    distanceToField < fenceClearance + vegetationRadius)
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

        private static int CompareVegetationCandidates(VegetationCandidate first, VegetationCandidate second)
        {
            int radialOrder = first.distanceSquaredFromCenter.CompareTo(second.distanceSquaredFromCenter);
            return radialOrder != 0 ? radialOrder : first.tieBreak.CompareTo(second.tieBreak);
        }

        private static Vector2 GetPolygonCentroid(IList<Vector3> polygon)
        {
            double twiceArea = 0d;
            double weightedX = 0d;
            double weightedZ = 0d;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector3 current = polygon[i];
                Vector3 next = polygon[(i + 1) % polygon.Count];
                double cross = (double)current.x * next.z - (double)next.x * current.z;
                twiceArea += cross;
                weightedX += (current.x + next.x) * cross;
                weightedZ += (current.z + next.z) * cross;
            }

            if (System.Math.Abs(twiceArea) > 0.000001d)
            {
                return new Vector2((float)(weightedX / (3d * twiceArea)), (float)(weightedZ / (3d * twiceArea)));
            }

            Vector2 average = Vector2.zero;
            for (int i = 0; i < polygon.Count; i++)
            {
                average += new Vector2(polygon[i].x, polygon[i].z);
            }
            return average / Mathf.Max(1, polygon.Count);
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
            Transform grass = CreateChildRoot(root, "Grass");
            Transform rocks = CreateChildRoot(root, "Rocks");
            Transform litter = CreateChildRoot(root, "GroundLitter");
            GenerationStats stats = new GenerationStats();
            yield return SpawnCategory(trees, _treePositions, catalogue != null ? catalogue.TreePrefabs : null,
                treeScaleRange, true, true, SpawnKind.Tree, stats);
            _treeSpawnComplete = true;
            yield return SpawnCategory(bushes, _bushPositions, catalogue != null ? catalogue.BushPrefabs : null,
                bushScaleRange, true, false, SpawnKind.Bush, stats);
            yield return SpawnCategory(grass, _grassPositions, catalogue != null ? catalogue.GrassPrefabs : null,
                grassScaleRange, false, false, SpawnKind.Grass, stats);
            yield return SpawnCategory(rocks, _rockPositions, catalogue != null ? catalogue.RockPrefabs : null,
                rockScaleRange, false, false, SpawnKind.Rock, stats);
            yield return SpawnCategory(litter, _litterPositions, catalogue != null ? catalogue.LitterPrefabs : null,
                litterScaleRange, false, false, SpawnKind.Litter, stats);
            _generationRoutine = null;
            Debug.Log(
                $"[AutoShepherd][Environment][Vegetation] candidates=trees:{_treePositions.Count},bushes:{_bushPositions.Count}," +
                $"grass:{_grassPositions.Count},rocks:{_rockPositions.Count},litter:{_litterPositions.Count}; " +
                $"spawned=trees:{stats.trees},bushes:{stats.bushes},grass:{stats.grass},rocks:{stats.rocks},litter:{stats.litter}; " +
                $"groundProjectionMisses={stats.groundProjectionMisses}; seed={randomSeed}.", this);
        }

        private enum SpawnKind { Tree, Bush, Grass, Rock, Litter }

        private sealed class GenerationStats
        {
            public int spawnedThisFrame;
            public int trees;
            public int bushes;
            public int grass;
            public int rocks;
            public int litter;
            public int groundProjectionMisses;
        }

        private IEnumerator SpawnCategory(
            Transform parent,
            IList<Vector3> positions,
            GameObject[] prefabs,
            Vector2 scaleRange,
            bool allowFallback,
            bool fallbackIsTree,
            SpawnKind kind,
            GenerationStats stats)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if (SpawnVegetation(parent, positions[i], prefabs, scaleRange, allowFallback, fallbackIsTree))
                {
                    switch (kind)
                    {
                        case SpawnKind.Tree: stats.trees++; break;
                        case SpawnKind.Bush: stats.bushes++; break;
                        case SpawnKind.Grass: stats.grass++; break;
                        case SpawnKind.Rock: stats.rocks++; break;
                        case SpawnKind.Litter: stats.litter++; break;
                    }
                }
                else if (prefabs != null && prefabs.Length > 0)
                {
                    stats.groundProjectionMisses++;
                }

                if (++stats.spawnedThisFrame >= Mathf.Max(1, instancesPerFrame))
                {
                    stats.spawnedThisFrame = 0;
                    yield return null;
                }
            }
        }

        private bool SpawnVegetation(
            Transform parent,
            Vector3 planarPosition,
            GameObject[] prefabs,
            Vector2 scaleRange,
            bool allowFallback,
            bool fallbackIsTree)
        {
            if (!TrySampleGround(planarPosition, out Vector3 position)) return false;

            GameObject prefab = ChoosePrefab(prefabs);
            if (prefab == null && !allowFallback) return false;
            GameObject instance = prefab != null
                ? Instantiate(prefab, position, Quaternion.identity, parent)
                : CreateFallback(fallbackIsTree, parent, position);
            float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)_random.NextDouble());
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