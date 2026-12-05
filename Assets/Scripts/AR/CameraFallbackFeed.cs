using System.Collections.Generic;
using UnityEngine;

namespace GeoGlow.AR
{
    /// <summary>
    /// Live AR camera preview for devices that cannot run an AR session (no ARCore, no Google Play Services
    /// for AR, standalone builds). AR tracking is the primary path; this keeps the app useful instead of
    /// showing a black screen when AR services are missing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraFallbackFeed : MonoBehaviour
    {
        [Tooltip("RawImage that receives the camera texture. Auto-found on this object when empty.")]
        [SerializeField] private UnityEngine.UI.RawImage targetImage;

        [Tooltip("Request the rear camera. The AR camera and navigation both assume the world-facing camera.")]
        [SerializeField] private bool preferRearCamera = true;

        private WebCamTexture webCam;
        private bool starting;

        public bool IsRunning => webCam != null && webCam.isPlaying;

        private void Awake()
        {
            if (targetImage == null)
                targetImage = GetComponent<UnityEngine.UI.RawImage>();

            if (targetImage != null)
            {
                targetImage.enabled = true;
                targetImage.raycastTarget = false;
                // The preview is the backdrop: force it behind every other graphic in this canvas.
                targetImage.transform.SetAsFirstSibling();
            }
        }

        private void Update()
        {
            if (webCam == null)
            {
                if (starting)
                    return;

                TryStart();
                return;
            }

            if (webCam.width < 100 || targetImage == null)
                return;

            FitToScreen();
        }

        private void OnDestroy()
        {
            Stop();
        }

        private void OnDisable()
        {
            Stop();
        }

        /// <summary>Stops and releases the camera. Always call this before an AR session takes the camera.</summary>
        public void Stop()
        {
            starting = false;

            if (webCam == null)
                return;

            if (webCam.isPlaying)
                webCam.Stop();

            if (targetImage != null && targetImage.texture == webCam)
                targetImage.texture = null;

            Destroy(webCam);
            webCam = null;
        }

        private void TryStart()
        {
            starting = true;

            WebCamDevice[] devices = WebCamTexture.devices;
            if (devices.Length == 0)
            {
                starting = false;
                return;
            }

            WebCamDevice selected = devices[0];
            for (int i = 0; i < devices.Length; i++)
            {
                if (preferRearCamera && !devices[i].isFrontFacing)
                {
                    selected = devices[i];
                    break;
                }

                if (!preferRearCamera && devices[i].isFrontFacing)
                {
                    selected = devices[i];
                    break;
                }
            }

            webCam = new WebCamTexture(selected.name, 1280, 720, 30);
            starting = false;

            if (targetImage != null)
                targetImage.texture = webCam;

            webCam.Play();
        }

        /// <summary>
        /// Cover-fits the preview inside its parent canvas and corrects the sensor rotation and mirroring,
        /// which varies per device.
        /// </summary>
        private void FitToScreen()
        {
            RectTransform rect = targetImage.rectTransform;
            RectTransform parent = rect.parent as RectTransform;
            if (parent == null)
                return;

            bool rotated = webCam.videoRotationAngle % 180 != 0;
            float width = rotated ? webCam.height : webCam.width;
            float height = rotated ? webCam.width : webCam.height;
            if (width < 1f || height < 1f)
                return;

            float scale = Mathf.Max(parent.rect.width / width, parent.rect.height / height);

            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(webCam.width * scale, webCam.height * scale);
            rect.localEulerAngles = new Vector3(0f, 0f, -webCam.videoRotationAngle);
            targetImage.uvRect = webCam.videoVerticallyMirrored
                ? new Rect(0f, 1f, 1f, -1f)
                : new Rect(0f, 0f, 1f, 1f);
        }
    }
}
