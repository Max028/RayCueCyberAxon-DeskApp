using System.Globalization;
using System.Net.Http;
using System.Text.Json.Nodes;

namespace CyberAxonDesk.Keys;

/// <summary>Current weather for a weather key: temperature and the WMO weather code.</summary>
public sealed record WeatherReading(double Temperature, int Code);

/// <summary>
/// Current weather from Open-Meteo (open-meteo.com): free, no account, no key. Only the city name typed on the key is
/// sent (to find it), then its coordinates. The window asks at most every 15 minutes per city, and only while a weather
/// key is on the page shown.
/// </summary>
public static class Weather
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    static readonly Dictionary<string, (double Lat, double Lon)> Places = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<WeatherReading> Current(string city, bool fahrenheit)
    {
        city = city.Trim();
        if (city.Length == 0) throw new InvalidOperationException(L.ErrNoCity);
        if (!Places.TryGetValue(city, out var place))
        {
            var found = JsonNode.Parse(await Http.GetStringAsync(
                $"https://geocoding-api.open-meteo.com/v1/search?count=1&language={L.Code.Split('-')[0]}&name={Uri.EscapeDataString(city)}"));
            var first = found?["results"]?[0] ?? throw new InvalidOperationException(L.F(L.ErrCityNotFound, city));
            place = Places[city] = (Number(first["latitude"]), Number(first["longitude"]));
        }
        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={place.Lat}&longitude={place.Lon}&current=temperature_2m,weather_code{(fahrenheit ? "&temperature_unit=fahrenheit" : "")}");
        var now = JsonNode.Parse(await Http.GetStringAsync(url))?["current"] ?? throw new InvalidOperationException(L.ErrWeather);
        return new WeatherReading(Number(now["temperature_2m"]), (int)Number(now["weather_code"]));
    }

    static double Number(JsonNode? node) => node?.GetValueKind() == System.Text.Json.JsonValueKind.Number
        ? node.GetValue<double>() : throw new InvalidOperationException(L.ErrWeather);

    /// <summary>A short word for a WMO weather code, as Open-Meteo returns it.</summary>
    public static string Describe(int code) => code switch
    {
        0 => L.WeatherClear,
        1 or 2 => L.WeatherPartly,
        3 => L.WeatherCloudy,
        45 or 48 => L.WeatherFog,
        >= 51 and <= 67 or >= 80 and <= 82 => L.WeatherRain,
        >= 71 and <= 77 or 85 or 86 => L.WeatherSnow,
        >= 95 => L.WeatherStorm,
        _ => "",
    };
}
