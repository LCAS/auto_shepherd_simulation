using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AutoShepherd
{
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class AutoShepherdGoalVisual : MonoBehaviour
    {
        [Min(0.1f)]
        [SerializeField] private float radius = 7.5f;
        [Range(32, 192)]
        [SerializeField] private int segmentCount = 96;
        [Min(0.1f)]
        [SerializeField] private float terrainSamplingResolution = 0.3f;
        [Min(0f)]
        [SerializeField] private float surfaceClearance = 0.03f;
        [SerializeField] private Collider groundCollider;
        [SerializeField] private LayerMask groundLayerMask = ~0;
        [SerializeField] private Material goalMaterial;
        [SerializeField] private Color goalColor = new Color(0.95f, 0.73f, 0.08f, 0.78f);

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _diskMesh;
        private MaterialPropertyBlock _propertyBlock;
        private Vector3 _lastBuiltPosition;
        private float _lastBuiltRadius = -1f;
        private bool _loggedMissingGround;

        public float Radius => radius;
        public Mesh GeneratedMesh => _diskMesh;

        public void SetRadius(float value)
        {
            float nextRadius = Mathf.Max(0.1f, value);
            if (Mathf.Approximately(radius, nextRadius) && transform.position == _lastBuiltPosition)
            {
                return;
            }

            radius = nextRadius;
            BuildMesh();
        }

        private void Awake()
        {
            BuildMesh();
        }

        private void Start()
        {
            BuildMesh();
        }

        private void LateUpdate()
        {
            if (_lastBuiltRadius < 0f || !Mathf.Approximately(radius, _lastBuiltRadius) ||
                (transform.position - _lastBuiltPosition).sqrMagnitude > 0.0001f)
            {
                BuildMesh();
            }
        }

        private void OnValidate()
        {
            radius = Mathf.Max(0.1f, radius);
            segmentCount = Mathf.Clamp(segmentCount, 32, 192);
            terrainSamplingResolution = Mathf.Max(0.1f, terrainSamplingResolution);
            surfaceClearance = Mathf.Max(0f, surfaceClearance);
            if (!Application.isPlaying)
            {
                BuildMesh();
            }
        }

        private void BuildMesh()
        {
            if (_meshFilter == null)
            {
                _meshFilter = GetComponent<MeshFilter>();
            }
            if (_meshRenderer == null)
            {
                _meshRenderer = GetComponent<MeshRenderer>();
            }

            ResolveGroundCollider();
            transform.localScale = Vector3.one;
            if (_diskMesh != null)
            {
                DestroyMesh(_diskMesh);
            }

            _diskMesh = new Mesh
            {
                name = "AutoShepherdTerrainGoal"
            };
            int radialSteps = Mathf.Clamp(Mathf.CeilToInt(radius / terrainSamplingResolution), 2, 128);
            int vertexCount = 1 + radialSteps * segmentCount;
            List<Vector3> vertices = new List<Vector3>(vertexCount);
            List<Vector2> uvs = new List<Vector2>(vertexCount);
            List<int> triangles = new List<int>(radialSteps * segmentCount * 6);
            AddSampledVertex(Vector3.zero, vertices, uvs);

            for (int ring = 1; ring <= radialSteps; ring++)
            {
                float ringRadius = radius * ring / radialSteps;
                for (int segment = 0; segment < segmentCount; segment++)
                {
                    float angle = (float)segment / segmentCount * Mathf.PI * 2f;
                    AddSampledVertex(new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius), vertices, uvs);
                }
            }

            int firstRing = 1;
            for (int segment = 0; segment < segmentCount; segment++)
            {
                int current = firstRing + segment;
                int next = firstRing + (segment + 1) % segmentCount;
                triangles.Add(0);
                triangles.Add(next);
                triangles.Add(current);
            }

            for (int ring = 1; ring < radialSteps; ring++)
            {
                int innerStart = 1 + (ring - 1) * segmentCount;
                int outerStart = 1 + ring * segmentCount;
                for (int segment = 0; segment < segmentCount; segment++)
                {
                    int innerCurrent = innerStart + segment;
                    int innerNext = innerStart + (segment + 1) % segmentCount;
                    int outerCurrent = outerStart + segment;
                    int outerNext = outerStart + (segment + 1) % segmentCount;
                    triangles.Add(innerCurrent);
                    triangles.Add(innerNext);
                    triangles.Add(outerCurrent);
                    triangles.Add(innerNext);
                    triangles.Add(outerNext);
                    triangles.Add(outerCurrent);
                }
            }

            _diskMesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _diskMesh.SetVertices(vertices);
            _diskMesh.SetUVs(0, uvs);
            _diskMesh.SetTriangles(triangles, 0);
            _diskMesh.RecalculateNormals();
            _diskMesh.RecalculateBounds();
            _meshFilter.sharedMesh = _diskMesh;

            if (goalMaterial != null)
            {
                _meshRenderer.sharedMaterial = goalMaterial;
            }
            else if (_meshRenderer.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (shader != null) _meshRenderer.sharedMaterial = new Material(shader) { name = "AutoShepherdGoalFallbackMaterial" };
            }

            _propertyBlock ??= new MaterialPropertyBlock();
            _propertyBlock.SetColor("_BaseColor", goalColor);
            _propertyBlock.SetColor("_Color", goalColor);
            _meshRenderer.SetPropertyBlock(_propertyBlock);

            _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            _meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _lastBuiltPosition = transform.position;
            _lastBuiltRadius = radius;
            Debug.Log($"[AutoShepherdGoalVisual] terrain mesh vertices={vertexCount}, radius={radius:F1}m, spacing={terrainSamplingResolution:F2}m.", this);
        }

        private void AddSampledVertex(Vector3 localHorizontal, List<Vector3> vertices, List<Vector2> uvs)
        {
            Vector3 world = transform.TransformPoint(new Vector3(localHorizontal.x, 0f, localHorizontal.z));
            float worldHeight = transform.position.y;
            if (TrySampleGroundHeight(world, out float sampledHeight))
            {
                worldHeight = sampledHeight;
                _loggedMissingGround = false;
            }
            else if (!_loggedMissingGround)
            {
                _loggedMissingGround = true;
                Debug.LogWarning("[AutoShepherdGoalVisual] Ground surface was unavailable; goal mesh uses target elevation until sampling recovers.", this);
            }

            Vector3 worldVertex = new Vector3(world.x, worldHeight + surfaceClearance, world.z);
            vertices.Add(transform.InverseTransformPoint(worldVertex));
            uvs.Add(new Vector2(0.5f + localHorizontal.x / (radius * 2f), 0.5f + localHorizontal.z / (radius * 2f)));
        }

        private void ResolveGroundCollider()
        {
            if (groundCollider != null) return;
            PlaneUndulation terrain = FindFirstObjectByType<PlaneUndulation>();
            if (terrain != null) groundCollider = terrain.GetComponent<Collider>();
        }

        private bool TrySampleGroundHeight(Vector3 worldPoint, out float height)
        {
            Vector3 origin = worldPoint + Vector3.up * 200f;
            Ray ray = new Ray(origin, Vector3.down);
            if (groundCollider != null && groundCollider.Raycast(ray, out RaycastHit groundHit, 500f))
            {
                height = groundHit.point.y;
                return true;
            }

            RaycastHit[] hits = Physics.RaycastAll(ray, 500f, groundLayerMask, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            height = 0f;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (!IsGroundHit(hit) || hit.distance >= closest) continue;
                closest = hit.distance;
                height = hit.point.y;
                found = true;
            }
            return found;
        }

        private bool IsGroundHit(RaycastHit hit)
        {
            Collider hitCollider = hit.collider;
            if (hitCollider == null || hit.normal.y < 0.25f || IsExcludedCollider(hitCollider.transform)) return false;
            return true;
        }

        private bool IsExcludedCollider(Transform colliderTransform)
        {
            Transform current = colliderTransform;
            while (current != null)
            {
                if (current == transform || current.CompareTag("Sheep") || current.CompareTag("Dog") || current.CompareTag("Fence") || current.CompareTag("Goal") || current.name == "DEBUG_VISUALS")
                {
                    return true;
                }
                current = current.parent;
            }
            return false;
        }

        private void OnDestroy()
        {
            if (_diskMesh != null) DestroyMesh(_diskMesh);
        }

        private static void DestroyMesh(Object mesh)
        {
            if (Application.isPlaying)
            {
                Destroy(mesh);
            }
            else
            {
                DestroyImmediate(mesh);
            }
        }
    }
}
