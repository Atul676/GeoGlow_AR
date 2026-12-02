using System.Collections.Generic;
using TMPro;
using UnityEngine;

#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>Requests the permissions the AR navigator needs when its home screen opens.</summary>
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

#if UNITY_ANDROID && !UNITY_EDITOR
        RequestMissingPermissions();
        RefreshLocationMessage();
#else
        if (statusText != null) statusText.text = DefaultMessage;
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void RequestMissingPermissions()
    {
        List<string> requested = new List<string>();
        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            requested.Add(Permission.Camera);
        if (!Permission.HasUserAuthorizedPermission(Permission.CoarseLocation))
            requested.Add(Permission.CoarseLocation);
        if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            requested.Add(Permission.FineLocation);

        if (requested.Count > 0) Permission.RequestUserPermissions(requested.ToArray());
    }

    private void Update()
    {
        RefreshLocationMessage();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) RefreshLocationMessage();
    }

    private void RefreshLocationMessage()
    {
        if (statusText == null) return;

        if (!Input.location.isEnabledByUser)
            statusText.text = LocationOffMessage;
        else if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation) &&
                 !Permission.HasUserAuthorizedPermission(Permission.CoarseLocation))
            statusText.text = "Allow Location access on your phone to use navigation.";
        else
            statusText.text = DefaultMessage;
    }
#endif
}
