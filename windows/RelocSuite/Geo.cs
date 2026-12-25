using System.Globalization;

namespace RelocSuite;

/// <summary>WGS-84 / GCJ-02 / BD-09 coordinate conversion with unit tests in mind.</summary>
public static class Geo
{
    private const double Pi = Math.PI;
    private const double A = 6378245.0;
    private const double Ee = 0.00669342162296594323;
    private const double XPi = Pi * 3000.0 / 180.0;

    public const double EarthRadiusKm = 6371.0088;

    public static bool OutOfChina(double lat, double lng) =>
        lng < 72.004 || lng > 137.8347 || lat < 0.8293 || lat > 55.8271;

    private static double TransformLat(double x, double y)
    {
        var ret = -100.0 + 2.0 * x + 3.0 * y + 0.2 * y * y + 0.1 * x * y + 0.2 * Math.Sqrt(Math.Abs(x));
        ret += (20.0 * Math.Sin(6.0 * x * Pi) + 20.0 * Math.Sin(2.0 * x * Pi)) * 2.0 / 3.0;
        ret += (20.0 * Math.Sin(y * Pi) + 40.0 * Math.Sin(y / 3.0 * Pi)) * 2.0 / 3.0;
        ret += (160.0 * Math.Sin(y / 12.0 * Pi) + 320.0 * Math.Sin(y * Pi / 30.0)) * 2.0 / 3.0;
        return ret;
    }

    private static double TransformLng(double x, double y)
    {
        var ret = 300.0 + x + 2.0 * y + 0.1 * x * x + 0.1 * x * y + 0.1 * Math.Sqrt(Math.Abs(x));
        ret += (20.0 * Math.Sin(6.0 * x * Pi) + 20.0 * Math.Sin(2.0 * x * Pi)) * 2.0 / 3.0;
        ret += (20.0 * Math.Sin(x * Pi) + 40.0 * Math.Sin(x / 3.0 * Pi)) * 2.0 / 3.0;
        ret += (150.0 * Math.Sin(x / 12.0 * Pi) + 300.0 * Math.Sin(x / 30.0 * Pi)) * 2.0 / 3.0;
        return ret;
    }

    public static (double Lat, double Lng) Wgs84ToGcj02(double lat, double lng)
    {
        if (OutOfChina(lat, lng)) return (lat, lng);
        var dLat = TransformLat(lng - 105.0, lat - 35.0);
        var dLng = TransformLng(lng - 105.0, lat - 35.0);
        var radLat = lat / 180.0 * Pi;
        var magic = Math.Sin(radLat);
        magic = 1 - Ee * magic * magic;
        var sqrtMagic = Math.Sqrt(magic);
        dLat = dLat * 180.0 / ((A * (1 - Ee)) / (magic * sqrtMagic) * Pi);
        dLng = dLng * 180.0 / (A / sqrtMagic * Math.Cos(radLat) * Pi);
        return (lat + dLat, lng + dLng);
    }

    public static (double Lat, double Lng) Gcj02ToWgs84(double lat, double lng)
    {
        if (OutOfChina(lat, lng)) return (lat, lng);
        var wLat = lat;
        var wLng = lng;
        for (var i = 0; i < 30; i++)
        {
            var (gLat, gLng) = Wgs84ToGcj02(wLat, wLng);
            var dLat = gLat - lat;
            var dLng = gLng - lng;
            if (Math.Abs(dLat) < 1e-10 && Math.Abs(dLng) < 1e-10) break;
            wLat -= dLat;
            wLng -= dLng;
        }
        return (wLat, wLng);
    }

    public static (double Lat, double Lng) Bd09ToGcj02(double lat, double lng)
    {
        var x = lng - 0.0065;
        var y = lat - 0.006;
        var z = Math.Sqrt(x * x + y * y) - 0.00002 * Math.Sin(y * XPi);
        var theta = Math.Atan2(y, x) - 0.000003 * Math.Cos(x * XPi);
        return (z * Math.Sin(theta), z * Math.Cos(theta));
    }

    public static (double Lat, double Lng) Gcj02ToBd09(double lat, double lng)
    {
        var x = lng;
        var y = lat;
        var z = Math.Sqrt(x * x + y * y) + 0.00002 * Math.Sin(y * XPi);
        var theta = Math.Atan2(y, x) + 0.000003 * Math.Cos(x * XPi);
        return (z * Math.Sin(theta) + 0.006, z * Math.Cos(theta) + 0.0065);
    }

    /// <summary>Convert any supported datum to WGS-84.</summary>
    public static (double Lat, double Lng) ToWgs84(double lat, double lng, string datum)
    {
        switch (datum.Trim().ToUpperInvariant())
        {
            case "GCJ-02":
            case "GCJ02":
                return Gcj02ToWgs84(lat, lng);
            case "BD-09":
            case "BD09":
            case "BD09LL":
                var gcj = Bd09ToGcj02(lat, lng);
                return Gcj02ToWgs84(gcj.Lat, gcj.Lng);
            default:
                return (lat, lng);
        }
    }

    public static (double Lat, double Lng) FromWgs84(double lat, double lng, string datum)
    {
        switch (datum.Trim().ToUpperInvariant())
        {
            case "GCJ-02":
            case "GCJ02":
                return Wgs84ToGcj02(lat, lng);
            case "BD-09":
            case "BD09":
            case "BD09LL":
                var gcj = Wgs84ToGcj02(lat, lng);
                return Gcj02ToBd09(gcj.Lat, gcj.Lng);
            default:
                return (lat, lng);
        }
    }

    public static double DistanceKm(double lat1, double lng1, double lat2, double lng2)
    {
        var dLat = (lat2 - lat1) * Pi / 180.0;
        var dLng = (lng2 - lng1) * Pi / 180.0;
        var rLat1 = lat1 * Pi / 180.0;
        var rLat2 = lat2 * Pi / 180.0;
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(rLat1) * Math.Cos(rLat2) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1.0, Math.Sqrt(h)));
    }

    public static bool IsValidLatLng(double lat, double lng) =>
        !double.IsNaN(lat) && !double.IsNaN(lng) && lat is >= -90 and <= 90 && lng is >= -180 and <= 180;

    public static bool TryParseLatLng(string? latText, string? lngText, out double lat, out double lng)
    {
        lat = 0; lng = 0;
        if (string.IsNullOrWhiteSpace(latText) || string.IsNullOrWhiteSpace(lngText)) return false;
        if (!double.TryParse(latText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out lat)) return false;
        if (!double.TryParse(lngText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out lng)) return false;
        return IsValidLatLng(lat, lng);
    }

    public static string Format(double value) => value.ToString("0.000000", CultureInfo.InvariantCulture);
}
