using UnityEngine;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;

namespace Ursaanimation.CubicFarmAnimals
{
    public class ImageCaptureCollector : MonoBehaviour
    {
        [Header("Image Capture")]
        [SerializeField] private Camera[] cameras;
        [SerializeField] private KeyCode captureKey = KeyCode.Space;
        [SerializeField] private string captureFolderName = "Captures";
        [SerializeField] private string rgbSuffix = "rgb";
        [SerializeField] private string rawSuffix = "raw";
        [SerializeField] private string gtSuffix = "gt";
        [Header("Ground Truth Capture")]
        [SerializeField] private string sheepTag = "Sheep";
        [SerializeField] private string dogTag = "Dog";
        [SerializeField] private LayerMask groundTruthCullingMask = ~0;
        [SerializeField] private Material groundTruthSheepMaterial;
        [SerializeField] private Material groundTruthDogMaterial;
        [SerializeField] private Color groundTruthBackgroundColor = Color.black;
        [Header("Raw Capture")]
        [SerializeField] private LayerMask rawNoDebugCullingMask = ~0;

        private void Update()
        {
            if (Input.GetKeyDown(captureKey))
            {
                StartCoroutine(CaptureAtEndOfFrame());
            }
        }

        private IEnumerator CaptureAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            CaptureAllCameras();
        }

        private void CaptureAllCameras()
        {
            if (cameras == null || cameras.Length == 0)
            {
                Debug.LogError("[ImageCaptureCollector] No cameras are assigned.", this);
                return;
            }

            string folderPath;
            try
            {
                folderPath = Path.Combine(Application.persistentDataPath, captureFolderName);
                Directory.CreateDirectory(folderPath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ImageCaptureCollector] Could not create capture folder: {ex}", this);
                return;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fffffff");
            HashSet<string> cameraNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Camera sourceCamera in cameras)
            {
                if (sourceCamera == null)
                {
                    Debug.LogError("[ImageCaptureCollector] A camera entry is unassigned.", this);
                    continue;
                }

                string cameraName = GetSafeCameraName(sourceCamera.gameObject.name);
                if (!cameraNames.Add(cameraName))
                {
                    Debug.LogError($"[ImageCaptureCollector] Camera name '{sourceCamera.gameObject.name}' conflicts with another capture name '{cameraName}'.", sourceCamera);
                    continue;
                }

                string prefix = Path.Combine(folderPath, $"{stamp}_{cameraName}");
                string rgbPath = $"{prefix}_{rgbSuffix}.png";
                string rawPath = $"{prefix}_{rawSuffix}.png";
                string gtPath = $"{prefix}_{gtSuffix}.png";

                try
                {
                    CaptureCameraToFile(sourceCamera, rgbPath);
                    CaptureCameraWithCullingMaskToFile(sourceCamera, rawNoDebugCullingMask, rawPath);
                    CaptureGroundTruthToFile(sourceCamera, gtPath);
                    Debug.Log($"[ImageCaptureCollector] Captured image set:\nRGB: {rgbPath}\nRAW: {rawPath}\nGT: {gtPath}", this);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[ImageCaptureCollector] Failed to capture '{sourceCamera.gameObject.name}': {ex}", sourceCamera);
                }
            }
        }

        private string GetSafeCameraName(string cameraName)
        {
            char[] chars = cameraName.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsControl(chars[i]) || "<>:\"/\\|?*".IndexOf(chars[i]) >= 0)
                {
                    chars[i] = '_';
                }
            }
            string safeName = new string(chars).TrimEnd(' ', '.');
            return string.IsNullOrEmpty(safeName) ? "_" : safeName;
        }

        private void CaptureGroundTruthToFile(Camera sourceCamera, string filePath)
        {
            if (groundTruthSheepMaterial == null)
            {
                throw new InvalidOperationException("Ground truth sheep material is not assigned.");
            }

            int originalCullingMask = sourceCamera.cullingMask;
            CameraClearFlags originalClearFlags = sourceCamera.clearFlags;
            Color originalBackgroundColor = sourceCamera.backgroundColor;
            Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
            List<Material> temporaryMaterials = new List<Material>();
            List<Renderer> temporarilyDisabledRenderers = new List<Renderer>();

            try
            {
                // Exclude debug visual layers in GT output using camera culling mask.
                sourceCamera.cullingMask = groundTruthCullingMask;
                sourceCamera.clearFlags = CameraClearFlags.SolidColor;
                sourceCamera.backgroundColor = groundTruthBackgroundColor;

                HashSet<Renderer> targetRenderers = CollectTargetRenderers();
                DisableNonTargetRenderers(targetRenderers, temporarilyDisabledRenderers);

                ApplyUniqueSheepOverrides(originalMaterials, temporaryMaterials);

                if (groundTruthDogMaterial != null)
                {
                    ApplyMaterialOverrideToTaggedObjects(dogTag, groundTruthDogMaterial, originalMaterials);
                }
                CaptureCameraToFile(sourceCamera, filePath);
            }
            finally
            {
                sourceCamera.cullingMask = originalCullingMask;
                sourceCamera.clearFlags = originalClearFlags;
                sourceCamera.backgroundColor = originalBackgroundColor;

                foreach (KeyValuePair<Renderer, Material[]> kvp in originalMaterials)
                {
                    if (kvp.Key != null)
                    {
                        kvp.Key.sharedMaterials = kvp.Value;
                    }
                }

                for (int i = 0; i < temporaryMaterials.Count; i++)
                {
                    if (temporaryMaterials[i] != null)
                    {
                        Destroy(temporaryMaterials[i]);
                    }
                }

                for (int i = 0; i < temporarilyDisabledRenderers.Count; i++)
                {
                    if (temporarilyDisabledRenderers[i] != null)
                    {
                        temporarilyDisabledRenderers[i].enabled = true;
                    }
                }
            }
        }

        private HashSet<Renderer> CollectTargetRenderers()
        {
            HashSet<Renderer> targetRenderers = new HashSet<Renderer>();
            AddTaggedRenderersToSet(sheepTag, targetRenderers);
            AddTaggedRenderersToSet(dogTag, targetRenderers);
            return targetRenderers;
        }

        private void AddTaggedRenderersToSet(string targetTag, HashSet<Renderer> targetRenderers)
        {
            GameObject[] taggedObjects = GameObject.FindGameObjectsWithTag(targetTag);
            for (int i = 0; i < taggedObjects.Length; i++)
            {
                Renderer[] renderers = taggedObjects[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    if (renderers[r] != null)
                    {
                        targetRenderers.Add(renderers[r]);
                    }
                }
            }
        }

        private void DisableNonTargetRenderers(HashSet<Renderer> targetRenderers, List<Renderer> temporarilyDisabledRenderers)
        {
            Renderer[] allRenderers = FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer renderer = allRenderers[i];
                if (renderer == null || !renderer.enabled || targetRenderers.Contains(renderer))
                {
                    continue;
                }

                renderer.enabled = false;
                temporarilyDisabledRenderers.Add(renderer);
            }
        }

        private void ApplyUniqueSheepOverrides(Dictionary<Renderer, Material[]> originalMaterials, List<Material> temporaryMaterials)
        {
            GameObject[] sheepObjects = GameObject.FindGameObjectsWithTag(sheepTag);
            for (int i = 0; i < sheepObjects.Length; i++)
            {
                Material sheepMaterial = new Material(groundTruthSheepMaterial);
                SetMaterialColor(sheepMaterial, GenerateUniqueSheepColor(i));
                temporaryMaterials.Add(sheepMaterial);

                Renderer[] renderers = sheepObjects[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (renderer == null || originalMaterials.ContainsKey(renderer))
                    {
                        continue;
                    }

                    Material[] shared = renderer.sharedMaterials;
                    originalMaterials[renderer] = shared;

                    Material[] overridden = new Material[shared.Length];
                    for (int m = 0; m < overridden.Length; m++)
                    {
                        overridden[m] = sheepMaterial;
                    }

                    renderer.sharedMaterials = overridden;
                }
            }
        }

        private Color GenerateUniqueSheepColor(int sheepIndex)
        {
            const float goldenRatio = 0.61803398875f;
            float hue = Mathf.Repeat(sheepIndex * goldenRatio, 1f);
            return Color.HSVToRGB(hue, 1f, 1f);
        }

        private void SetMaterialColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
        }

        private void ApplyMaterialOverrideToTaggedObjects(string targetTag, Material overrideMaterial, Dictionary<Renderer, Material[]> originalMaterials)
        {
            GameObject[] taggedObjects = GameObject.FindGameObjectsWithTag(targetTag);
            for (int i = 0; i < taggedObjects.Length; i++)
            {
                Renderer[] renderers = taggedObjects[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (renderer == null || originalMaterials.ContainsKey(renderer))
                    {
                        continue;
                    }

                    Material[] shared = renderer.sharedMaterials;
                    originalMaterials[renderer] = shared;

                    Material[] overridden = new Material[shared.Length];
                    for (int m = 0; m < overridden.Length; m++)
                    {
                        overridden[m] = overrideMaterial;
                    }

                    renderer.sharedMaterials = overridden;
                }
            }
        }

        private void CaptureCameraToFile(Camera sourceCamera, string filePath)
        {
            if (sourceCamera == null)
            {
                throw new InvalidOperationException("Source camera is null.");
            }

            int width = sourceCamera.pixelWidth;
            int height = sourceCamera.pixelHeight;
            if (width <= 0 || height <= 0)
            {
                throw new InvalidOperationException($"Camera '{sourceCamera.gameObject.name}' has invalid capture dimensions {width}x{height}.");
            }

            RenderTexture renderTexture = new RenderTexture(width, height, 24);
            Texture2D screenshot = new Texture2D(width, height, TextureFormat.RGB24, false);

            RenderTexture previousTarget = sourceCamera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;

            try
            {
                sourceCamera.targetTexture = renderTexture;
                sourceCamera.Render();

                RenderTexture.active = renderTexture;
                screenshot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                screenshot.Apply();

                using (FileStream file = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write))
                {
                    byte[] png = screenshot.EncodeToPNG();
                    file.Write(png, 0, png.Length);
                }
            }
            finally
            {
                sourceCamera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;

                Destroy(renderTexture);
                Destroy(screenshot);
            }
        }

        private void CaptureCameraWithCullingMaskToFile(Camera sourceCamera, LayerMask cullingMask, string filePath)
        {
            if (sourceCamera == null)
            {
                throw new InvalidOperationException("Source camera is null.");
            }

            int originalCullingMask = sourceCamera.cullingMask;
            try
            {
                sourceCamera.cullingMask = cullingMask;
                CaptureCameraToFile(sourceCamera, filePath);
            }
            finally
            {
                sourceCamera.cullingMask = originalCullingMask;
            }
        }
    }
}
