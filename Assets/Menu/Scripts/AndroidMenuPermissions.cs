using TMPro;
using UnityEngine;

#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Shows the access note on the home screen. The actual permission request is owned by the AR scene's
/// <c>ArPermissionGate</c>; this only reports state so the home screen never races a second dialog.
/// </summary>
public sealed class AndroidMenuPermissions : MonoBehaviour
{
    [SerializeField] private TMP_Text statusText;
    private const string DefaultMessage = "Location and camera access are needed for navigation.";
    private const string LocationOffMessage = "Turn on Location in your phone settings to use navigation.";

    public void Bind(TMP_Text message)
    {
        statusText = message;
    }

    private void Start()
    {
        if (statusText == null)
            Debug.LogError("GeoGlow menu permissions: the home access note reference is missing.", this);

        RefreshLocationMessage();
    }

    private float nextRefreshTime;

    private void Update()
    {
        // Poll on an interval instead of every frame: these calls cross into Java and are not free.
        if (Time.unscaledTime < nextRefreshTime)
            return;

        nextRefreshTime = Time.unscaledTime + 1f;
        RefreshLocationMessage();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            RefreshLocationMessage();
    }

    private void RefreshLocationMessage()
    {
        if (statusText == null) return;

        if (!Input.location.isEnabledByUser)
            statusText.text = LocationOffMessage;
#if UNITY_ANDROID && !UNITY_EDITOR
        else if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation) &&
                 !Permission.HasUserAuthorizedPermission(Permission.CoarseLocation))
            statusText.text = "Allow Location access on your phone to use navigation.";
#endif
        else
            statusText.text = DefaultMessage;
    }
}
