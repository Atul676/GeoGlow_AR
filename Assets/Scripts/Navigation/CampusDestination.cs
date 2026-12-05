using System;
using UnityEngine;

[Serializable]
public sealed class CampusDestination
{
    public string name;
    public string category;
    public string areaLabel;
    public string sceneName;
    public double latitude;
    public double longitude;

    public CampusDestination(string name, string category, string areaLabel, string sceneName, double latitude, double longitude)
    {
        this.name = name;
        this.category = category;
        this.areaLabel = areaLabel;
        this.sceneName = sceneName;
        this.latitude = latitude;
        this.longitude = longitude;
    }
}

public static class CampusDestinationCatalog
{
    // Single source of truth for every destination in the app: the home list, the filters, the search, the
    // AR target and the waypoint all read from this array. sceneName is only used by the legacy
    // per-destination scenes; the AR scene resolves the target from latitude/longitude.
    public static readonly CampusDestination[] All =
    {
        new CampusDestination("Main Auditorium", "Academic", "JP Auditorium", "GeoGlowMain 2", 12.752883240832475d, 80.20009857106929d),
        new CampusDestination("Central Library", "Library", "Campus library", "GeoGlowMain", 12.751270369862866d, 80.19652878148224d),
        new CampusDestination("Main Canteen", "Canteen", "Campus dining", "GeoGlowMain 1", 12.753226440409756d, 80.19469470731379d),
        new CampusDestination("Vama Sundari park", "Outdoor", "Campus green space", "GeoGlowMain 9", 12.752828296090845d, 80.1964408730603d),
        new CampusDestination("Mini Auditorium", "Academic", "Campus venue", "GeoGlowMain 5", 12.750783029455512d, 80.19375359282002d),
        new CampusDestination("Sports Complex", "Sports", "Campus recreation", "GeoGlowMain 10", 12.753279652043158d, 80.19431020824885d),
        new CampusDestination("Gents Hostel", "Hostel", "Student residence", "GeoGlowMain 6", 12.750188635629364d, 80.1993659727656d),
        new CampusDestination("First Year Block", "Academic", "SNUC First Year Block", "GeoGlowMain 8", 12.751902890219352d, 80.19711557432547d),
        new CampusDestination("Management", "Admin", "Management building", "GeoGlowMain 3", 12.752882993079695d, 80.19910263533679d),
        new CampusDestination("Law", "Academic", "Law building", "GeoGlowMain 4", 12.753236048361801d, 80.19790485206032d),
        new CampusDestination("Health care", "Services", "Campus health care", "GeoGlowMain 7", 12.74909092201752d, 80.19820534204622d)
    };
}
