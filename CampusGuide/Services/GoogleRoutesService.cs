using System.Net.Http.Json;
using System.Text.Json;
using CampusGuide.Models;

namespace CampusGuide.Services
{
    public class GoogleRoutesService : IRoutingService
    {
        private readonly HttpClient httpClient = new();

        public async Task<NavigationRoute> GetWalkingRouteAsync(
            Coordinates origin,
            Coordinates destination,
            CancellationToken cancellationToken = default)
        {
            var apiKey = GetGoogleMapsApiKey();
            if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_GOOGLE_MAPS_API_KEY")
                throw new InvalidOperationException("Google Maps API key is not configured.");

            var requestBody = new
            {
                origin = new
                {
                    location = new
                    {
                        latLng = new
                        {
                            latitude = origin.Latitude,
                            longitude = origin.Longitude
                        }
                    }
                },
                destination = new
                {
                    location = new
                    {
                        latLng = new
                        {
                            latitude = destination.Latitude,
                            longitude = destination.Longitude
                        }
                    }
                },
                travelMode = "WALK",
                polylineQuality = "HIGH_QUALITY",
                polylineEncoding = "ENCODED_POLYLINE",
                languageCode = "en-US",
                units = "METRIC"
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://routes.googleapis.com/directions/v2:computeRoutes");

            request.Content = JsonContent.Create(requestBody);
            request.Headers.Add("X-Goog-Api-Key", apiKey);
            request.Headers.Add(
                "X-Goog-FieldMask",
                "routes.distanceMeters,routes.duration,routes.polyline.encodedPolyline," +
                "routes.legs.steps.distanceMeters,routes.legs.steps.staticDuration," +
                "routes.legs.steps.startLocation,routes.legs.steps.endLocation," +
                "routes.legs.steps.navigationInstruction");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"Routes API error ({(int)response.StatusCode}): {json}");

            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("routes", out var routes) ||
                routes.GetArrayLength() == 0)
                throw new InvalidOperationException("No walking route was returned for this destination.");

            var routeElement = routes[0];
            var route = new NavigationRoute
            {
                DistanceMeters = GetInt(routeElement, "distanceMeters"),
                Duration = ParseDuration(GetString(routeElement, "duration"))
            };

            if (routeElement.TryGetProperty("polyline", out var polyline) &&
                polyline.TryGetProperty("encodedPolyline", out var encoded))
            {
                route.PolylinePoints = DecodePolyline(encoded.GetString() ?? string.Empty);
            }

            if (routeElement.TryGetProperty("legs", out var legs))
            {
                foreach (var leg in legs.EnumerateArray())
                {
                    if (!leg.TryGetProperty("steps", out var steps))
                        continue;

                    foreach (var stepElement in steps.EnumerateArray())
                    {
                        var step = new NavigationStep
                        {
                            DistanceMeters = GetInt(stepElement, "distanceMeters"),
                            Duration = ParseDuration(GetString(stepElement, "staticDuration")),
                            Start = ReadLatLng(stepElement, "startLocation"),
                            End = ReadLatLng(stepElement, "endLocation")
                        };

                        if (stepElement.TryGetProperty("navigationInstruction", out var nav))
                        {
                            step.Instruction = GetString(nav, "instructions");
                            step.Maneuver = GetString(nav, "maneuver");
                        }

                        if (string.IsNullOrWhiteSpace(step.Instruction))
                            step.Instruction = "Continue on the route";

                        route.Steps.Add(step);
                    }
                }
            }

            return route;
        }

        private static string GetGoogleMapsApiKey()
        {
#if ANDROID
            var context = Android.App.Application.Context;
            var resourceId = context.Resources?.GetIdentifier(
                "google_maps_api_key",
                "string",
                context.PackageName) ?? 0;

            return resourceId == 0
                ? string.Empty
                : context.GetString(resourceId) ?? string.Empty;
#else
            return string.Empty;
#endif
        }

        private static int GetInt(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) && value.TryGetInt32(out var result)
                ? result
                : 0;

        private static string GetString(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value)
                ? value.GetString() ?? string.Empty
                : string.Empty;

        private static TimeSpan ParseDuration(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return TimeSpan.Zero;

            value = value.TrimEnd('s');
            return double.TryParse(
                value,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out var seconds)
                ? TimeSpan.FromSeconds(seconds)
                : TimeSpan.Zero;
        }

        private static Coordinates ReadLatLng(JsonElement parent, string property)
        {
            if (!parent.TryGetProperty(property, out var location) ||
                !location.TryGetProperty("latLng", out var latLng))
                return new Coordinates();

            return new Coordinates
            {
                Latitude = latLng.TryGetProperty("latitude", out var lat) ? lat.GetDouble() : 0,
                Longitude = latLng.TryGetProperty("longitude", out var lng) ? lng.GetDouble() : 0
            };
        }

        private static List<Coordinates> DecodePolyline(string encoded)
        {
            var points = new List<Coordinates>();
            if (string.IsNullOrEmpty(encoded))
                return points;

            int index = 0;
            int latitude = 0;
            int longitude = 0;

            while (index < encoded.Length)
            {
                latitude += DecodeValue(encoded, ref index);
                longitude += DecodeValue(encoded, ref index);

                points.Add(new Coordinates
                {
                    Latitude = latitude / 1E5,
                    Longitude = longitude / 1E5
                });
            }

            return points;
        }

        private static int DecodeValue(string encoded, ref int index)
        {
            int result = 0;
            int shift = 0;
            int b;

            do
            {
                b = encoded[index++] - 63;
                result |= (b & 0x1f) << shift;
                shift += 5;
            } while (b >= 0x20 && index < encoded.Length);

            return (result & 1) != 0 ? ~(result >> 1) : result >> 1;
        }
    }
}
