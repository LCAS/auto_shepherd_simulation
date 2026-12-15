using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace AutoShepherd
{
    public sealed class AutoShepherdBrandingController : MonoBehaviour
    {
        [Header("Optional supplied assets")]
        [SerializeField] private Sprite lightLogo;
        [SerializeField] private Sprite darkLogo;
        [SerializeField] private bool useLightLogo = true;
        [SerializeField] private Image[] immersiveLogoTargets = new Image[0];
        [SerializeField] private RectTransform[] presentationModeRoots = new RectTransform[0];
        [SerializeField] private TMP_Text[] projectTitleTargets = new TMP_Text[0];

        public void Configure(Sprite lightLogoAsset, Sprite darkLogoAsset, Image[] targets)
        {
            lightLogo = lightLogoAsset;
            darkLogo = darkLogoAsset;
            immersiveLogoTargets = targets ?? new Image[0];
            ApplyBranding();
        }

        private void Awake()
        {
            ApplyBranding();
        }

        private void ApplyBranding()
        {
            Sprite selectedLogo = useLightLogo ? lightLogo : darkLogo;
            for (int i = 0; i < projectTitleTargets.Length; i++)
            {
                if (projectTitleTargets[i] != null)
                {
                    projectTitleTargets[i].enabled = false;
                }
            }

            for (int i = 0; i < immersiveLogoTargets.Length; i++)
            {
                Image target = immersiveLogoTargets[i];
                if (target == null)
                {
                    continue;
                }

                target.sprite = selectedLogo;
                target.preserveAspect = true;
                target.raycastTarget = false;
                target.enabled = selectedLogo != null;
            }

            if (selectedLogo == null)
            {
                return;
            }

            for (int i = 0; i < presentationModeRoots.Length; i++)
            {
                RectTransform root = presentationModeRoots[i];
                if (root == null)
                {
                    continue;
                }

                Transform logoParent = FindDescendant(root, "SharedBranding") ?? root;
                Transform logoTransform = logoParent.Find("AutoShepherdOfficialLogo");
                if (logoTransform == null)
                {
                    GameObject logoObject = new GameObject("AutoShepherdOfficialLogo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    logoObject.layer = logoParent.gameObject.layer;
                    logoTransform = logoObject.transform;
                    logoTransform.SetParent(logoParent, false);
                }

                RectTransform logoRect = (RectTransform)logoTransform;
                logoRect.anchorMin = new Vector2(0f, 1f);
                logoRect.anchorMax = new Vector2(0f, 1f);
                logoRect.pivot = new Vector2(0f, 1f);
                logoRect.anchoredPosition = new Vector2(12f, -4f);
                logoRect.sizeDelta = new Vector2(320f, 90f);

                Image logoImage = logoTransform.GetComponent<Image>();
                logoImage.sprite = selectedLogo;
                logoImage.preserveAspect = true;
                logoImage.raycastTarget = false;
                logoImage.color = Color.white;
            }
        }

        private static Transform FindDescendant(Transform parent, string childName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName)
                {
                    return child;
                }

                Transform descendant = FindDescendant(child, childName);
                if (descendant != null)
                {
                    return descendant;
                }
            }

            return null;
        }
    }
}
