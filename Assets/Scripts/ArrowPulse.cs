using GeoGlow.Navigation;
using UnityEngine;

/// <summary>
/// Gently pulses the arrow scale when GPS accuracy is good (&lt;= 15m), and dims the visual when the signal is
/// poor (&gt; 50m) or not yet acquired.
///
/// Uses a <see cref="MaterialPropertyBlock"/> instead of <c>renderer.material</c>: the old version cloned a
/// material per instance and never destroyed it, leaking one material per scene load.
/// </summary>
public sealed class ArrowPulse : MonoBehaviour
{
    [Header("Pulse Settings (Good Signal <= 15m)")]
    [Tooltip("Maximum scale expansion during pulse")]
    public float pulseAmount = 0.08f;
    [Tooltip("Speed of the pulse animation")]
    public float pulseSpeed = 1.2f;

    [Header("Signal Thresholds (Meters)")]
    public float goodSignalThreshold = 15f;
    public float poorSignalThreshold = 50f;

    private Renderer arrowRenderer;
    private MaterialPropertyBlock propertyBlock;
    private Color originalColor = Color.white;
    private Color dimmedColor = new Color(0.35f, 0.4f, 0.45f, 1f);
    private Vector3 baseScale;
    private bool hasColor;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Start()
    {
        baseScale = transform.localScale;
        arrowRenderer = GetComponentInChildren<Renderer>();

        if (arrowRenderer == null)
            return;

        propertyBlock = new MaterialPropertyBlock();

        Material sharedMaterial = arrowRenderer.sharedMaterial;
        if (sharedMaterial == null)
            return;

        if (sharedMaterial.HasProperty(BaseColorId))
        {
            originalColor = sharedMaterial.GetColor(BaseColorId);
            hasColor = true;
        }
        else if (sharedMaterial.HasProperty(ColorId))
        {
            originalColor = sharedMaterial.GetColor(ColorId);
            hasColor = true;
        }
        else
        {
            hasColor = true;
        }
    }

    private void Update()
    {
        NavigationSession session = NavigationSession.Instance;
        bool hasFix = session != null && session.HasLocationFix;
        float accuracy = session != null ? session.AccuracyMeters : 999f;

        if (hasFix && accuracy <= goodSignalThreshold)
        {
            float pulse = 1f + Mathf.PingPong(Time.unscaledTime * pulseSpeed, pulseAmount);
            transform.localScale = baseScale * pulse;
            SetColor(Color.Lerp(GetCurrentColor(), originalColor, Time.deltaTime * 5f));
        }
        else if (hasFix && accuracy <= poorSignalThreshold)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Time.deltaTime * 5f);
            SetColor(Color.Lerp(GetCurrentColor(), originalColor, Time.deltaTime * 5f));
        }
        else
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Time.deltaTime * 5f);
            SetColor(Color.Lerp(GetCurrentColor(), dimmedColor, Time.deltaTime * 3f));
        }
    }

    private Color GetCurrentColor()
    {
        return hasColor ? originalColor : Color.white;
    }

    private void SetColor(Color color)
    {
        if (arrowRenderer == null || propertyBlock == null || !hasColor)
            return;

        arrowRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        arrowRenderer.SetPropertyBlock(propertyBlock);
    }

    private void OnDisable()
    {
        if (arrowRenderer == null)
            return;

        // Restore the shared material's appearance without owning a cloned material.
        arrowRenderer.SetPropertyBlock(null);
        transform.localScale = baseScale;
    }
}
