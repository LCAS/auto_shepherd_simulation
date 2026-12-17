using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AutoShepherd
{
    [DisallowMultipleComponent]
    public sealed class AutoShepherdCloudscape : MonoBehaviour
    {
        [Header("Cloud prefabs")]
        [SerializeField] private GameObject cloudAPrefab;
        [SerializeField] private GameObject cloudBPrefab;

        [Header("Cloud complexes")]
        [SerializeField, Min(1)] private int clusterCount = 100;
        [SerializeField, Min(1)] private int minComponentsPerCluster = 6;
        [SerializeField, Min(1)] private int maxComponentsPerCluster = 9;
        [SerializeField, Min(0.1f)] private float clusterRadius = 130f;
        [SerializeField, Min(100f)] private float coverageRadius = 1000f;
        [SerializeField] private Vector2 componentScaleRange = new Vector2(1f, 2.2f);
        [SerializeField, Min(0f)] private float componentHeightSpread = 20f;

        [Header("Sky movement")]
        [SerializeField] private float altitude = 180f;
        [SerializeField, Min(1f)] private float travelDistance = 340f;
        [SerializeField] private Vector2 speedRange = new Vector2(1.2f, 2.4f);
        [SerializeField] private int randomSeed = 47291;

        private readonly List<CloudCluster> _clusters = new List<CloudCluster>();
        private readonly Dictionary<Material, Material> _transparentMaterials = new Dictionary<Material, Material>();
        private System.Random _random;
        private float _nextAlphaRefreshTime;
        private const float AlphaRefreshInterval = 0.1f;

        public int ActiveCloudComponentCount { get; private set; }

        private sealed class CloudCluster
        {
            public Transform Root;
            public Vector3 StartPosition;
            public Vector3 Direction;
            public float DistanceTravelled;
            public float Speed;
            public readonly List<CloudPart> Parts = new List<CloudPart>();
        }

        private sealed class CloudPart
        {
            public Renderer Renderer;
            public MaterialPropertyBlock PropertyBlock;
            public Color Tint;
            public float BaseAlpha;
            public float PulseOffset;
        }

        private void Start()
        {
            UpgradeLegacyCloudLayout();
            BuildCloudscape();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            bool refreshAlpha = Time.time >= _nextAlphaRefreshTime;
            if (refreshAlpha)
            {
                _nextAlphaRefreshTime = Time.time + AlphaRefreshInterval;
            }

            foreach (CloudCluster cluster in _clusters)
            {
                cluster.DistanceTravelled += cluster.Speed * deltaTime;
                if (cluster.DistanceTravelled >= travelDistance)
                {
                    cluster.DistanceTravelled %= travelDistance;
                }

                float progress = cluster.DistanceTravelled / travelDistance;
                cluster.Root.position = cluster.StartPosition + cluster.Direction * cluster.DistanceTravelled;
                if (!refreshAlpha)
                {
                    continue;
                }

                float horizonFade = Mathf.SmoothStep(0f, 1f, progress / 0.12f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (progress - 0.82f) / 0.18f));
                foreach (CloudPart part in cluster.Parts)
                {
                    float pulse = 0.3f + 0.7f * (0.5f + 0.5f * Mathf.Sin(Time.time * 0.22f + part.PulseOffset));
                    SetAlpha(part, part.BaseAlpha * pulse * horizonFade);
                }
            }
        }

        private void OnValidate()
        {
            clusterCount = Mathf.Max(1, clusterCount);
            minComponentsPerCluster = Mathf.Max(1, minComponentsPerCluster);
            maxComponentsPerCluster = Mathf.Max(minComponentsPerCluster, maxComponentsPerCluster);
            clusterRadius = Mathf.Max(0.1f, clusterRadius);
            coverageRadius = Mathf.Max(100f, coverageRadius);
            componentHeightSpread = Mathf.Max(0f, componentHeightSpread);
            travelDistance = Mathf.Max(1f, travelDistance);
            componentScaleRange.x = Mathf.Max(0.01f, componentScaleRange.x);
            componentScaleRange.y = Mathf.Max(componentScaleRange.x, componentScaleRange.y);
            speedRange.x = Mathf.Max(0.01f, speedRange.x);
            speedRange.y = Mathf.Max(speedRange.x, speedRange.y);
        }

        private void OnDestroy()
        {
            foreach (Material material in _transparentMaterials.Values)
            {
                if (Application.isPlaying)
                {
                    Destroy(material);
                }
                else
                {
                    DestroyImmediate(material);
                }
            }

            _transparentMaterials.Clear();
        }

        private void BuildCloudscape()
        {
            if (cloudAPrefab == null && cloudBPrefab == null)
            {
                Debug.LogWarning("[AutoShepherdCloudscape] Assign Cloud-A and/or Cloud-B prefabs to build the sky.", this);
                return;
            }

            _random = new System.Random(randomSeed);
            for (int clusterIndex = 0; clusterIndex < clusterCount; clusterIndex++)
            {
                BuildCluster(clusterIndex);
            }

            Debug.Log($"[AutoShepherdCloudscape] Built {_clusters.Count} cloud complexes with {ActiveCloudComponentCount} cloud meshes within {GetEffectiveCoverageRadius():0}m radius at {altitude:0}m altitude.", this);
        }

        private void BuildCluster(int clusterIndex)
        {
            float directionAngle = NextFloat(0f, Mathf.PI * 2f);
            Vector3 direction = new Vector3(Mathf.Cos(directionAngle), 0f, Mathf.Sin(directionAngle));
            Vector3 clusterCenter = GetClusterCenter(clusterIndex);
            clusterCenter.y += altitude + NextFloat(-componentHeightSpread, componentHeightSpread);
            Vector3 startPosition = clusterCenter - direction * (travelDistance * 0.5f);

            GameObject clusterRoot = new GameObject($"Cloud Complex {clusterIndex + 1}");
            clusterRoot.transform.SetParent(transform, true);
            clusterRoot.transform.position = clusterCenter;

            CloudCluster cluster = new CloudCluster
            {
                Root = clusterRoot.transform,
                StartPosition = startPosition,
                Direction = direction,
                DistanceTravelled = travelDistance * 0.5f,
                Speed = NextFloat(speedRange.x, speedRange.y)
            };

            int componentCount = _random.Next(minComponentsPerCluster, maxComponentsPerCluster + 1);
            for (int componentIndex = 0; componentIndex < componentCount; componentIndex++)
            {
                GameObject prefab = SelectPrefab();
                if (prefab == null)
                {
                    continue;
                }

                GameObject cloud = Instantiate(prefab, clusterRoot.transform, false);
                float angle = NextFloat(0f, Mathf.PI * 2f);
                float radius = Mathf.Sqrt(NextFloat(0f, 1f)) * clusterRadius;
                cloud.transform.localPosition = new Vector3(
                    Mathf.Cos(angle) * radius,
                    NextFloat(-componentHeightSpread, componentHeightSpread),
                    Mathf.Sin(angle) * radius);
                cloud.transform.localRotation = Quaternion.Euler(0f, NextFloat(0f, 360f), 0f);
                float scale = NextFloat(componentScaleRange.x, componentScaleRange.y);
                cloud.transform.localScale = Vector3.one * scale;

                foreach (Collider cloudCollider in cloud.GetComponentsInChildren<Collider>(true))
                {
                    cloudCollider.enabled = false;
                }

                foreach (Renderer cloudRenderer in cloud.GetComponentsInChildren<Renderer>(true))
                {
                    PrepareTransparentMaterials(cloudRenderer);
                    cloudRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    cloudRenderer.receiveShadows = false;
                    cluster.Parts.Add(new CloudPart
                    {
                        Renderer = cloudRenderer,
                        PropertyBlock = new MaterialPropertyBlock(),
                        Tint = GetRendererTint(cloudRenderer),
                        BaseAlpha = NextFloat(0.72f, 1f),
                        PulseOffset = NextFloat(0f, Mathf.PI * 2f)
                    });
                    ActiveCloudComponentCount++;
                }
            }

            if (cluster.Parts.Count > 0)
            {
                _clusters.Add(cluster);
            }
            else
            {
                Destroy(clusterRoot);
            }
        }

        private Vector3 GetClusterCenter(int clusterIndex)
        {
            float normalizedRadius = Mathf.Sqrt((clusterIndex + 0.5f) / clusterCount);
            float pointSpacing = coverageRadius / Mathf.Sqrt(clusterCount);
            float radius = Mathf.Clamp(
                coverageRadius * normalizedRadius + NextFloat(-pointSpacing * 0.12f, pointSpacing * 0.12f),
                0f,
                GetEffectiveCoverageRadius());
            float angle = clusterIndex * 2.39996323f + NextFloat(-0.12f, 0.12f);
            return transform.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        private float GetEffectiveCoverageRadius()
        {
            return coverageRadius > 1f ? coverageRadius : 1000f;
        }

        private void UpgradeLegacyCloudLayout()
        {
            bool oldDefaultLayout = (clusterCount == 6 && Mathf.Approximately(altitude, 82f)) ||
                (clusterCount == 16 && Mathf.Approximately(altitude, 108f));
            if (!oldDefaultLayout)
            {
                return;
            }

            clusterCount = 100;
            minComponentsPerCluster = 6;
            maxComponentsPerCluster = 9;
            clusterRadius = 130f;
            coverageRadius = 1000f;
            componentScaleRange = new Vector2(1f, 2.2f);
            componentHeightSpread = 20f;
            altitude = 180f;
        }

        private GameObject SelectPrefab()
        {
            if (cloudAPrefab == null) return cloudBPrefab;
            if (cloudBPrefab == null) return cloudAPrefab;
            return _random.Next(0, 2) == 0 ? cloudAPrefab : cloudBPrefab;
        }

        private void PrepareTransparentMaterials(Renderer cloudRenderer)
        {
            Material[] materials = cloudRenderer.sharedMaterials;
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                Material source = materials[materialIndex];
                if (source == null)
                {
                    continue;
                }

                if (!_transparentMaterials.TryGetValue(source, out Material transparent))
                {
                    transparent = new Material(source)
                    {
                        name = $"{source.name} (Cloud Transparent)"
                    };
                    ConfigureTransparency(transparent);
                    _transparentMaterials.Add(source, transparent);
                }

                materials[materialIndex] = transparent;
            }

            cloudRenderer.sharedMaterials = materials;
        }

        private static void ConfigureTransparency(Material material)
        {
            if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 3f);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_DstBlend")) material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetInt("_ZWrite", 0);

            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void SetAlpha(CloudPart part, float alpha)
        {
            part.Renderer.GetPropertyBlock(part.PropertyBlock);
            Color color = part.Tint;
            color.a = alpha;
            part.PropertyBlock.SetColor("_Color", color);
            part.PropertyBlock.SetColor("_BaseColor", color);
            part.Renderer.SetPropertyBlock(part.PropertyBlock);
        }

        private static Color GetRendererTint(Renderer cloudRenderer)
        {
            Material material = cloudRenderer.sharedMaterial;
            if (material != null && material.HasProperty("_BaseColor"))
            {
                return material.GetColor("_BaseColor");
            }
            if (material != null && material.HasProperty("_Color"))
            {
                return material.GetColor("_Color");
            }

            return Color.white;
        }

        private float NextFloat(float minimum, float maximum)
        {
            return minimum + (float)_random.NextDouble() * (maximum - minimum);
        }
    }
}