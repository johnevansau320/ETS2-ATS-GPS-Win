using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace Ets2Gps;

/// <summary>
/// TruckSim GPS PC Telemetry 2.1 and later answers only clients that say who they are: a device id (32 lowercase hex
/// characters, X-TSGPS-Device) and a name (X-TSGPS-Device-Name). This app shows up under that name in PC Telemetry's
/// device list as a "Manual" connection, and the user can remove it there. The id is made once and kept in the app's
/// settings folder. No pairing key is used and nothing else is claimed about the app.
/// </summary>
public static class TsGpsDevice
{
    public const string Name = "ETS2-ATS GPS (Windows)";
    static readonly object Gate = new();
    static string? id;

    public static string FilePath => Path.Combine(AppSettings.Dir, "tsgps-device-id.txt");

    public static string Id
    {
        get
        {
            lock (Gate)
            {
                if (id != null) return id;
                try
                {
                    string s = File.ReadAllText(FilePath).Trim();
                    if (IsValid(s)) return id = s;
                }
                catch { /* not made yet */ }
                id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
                try { Directory.CreateDirectory(AppSettings.Dir); File.WriteAllText(FilePath, id); } catch { /* kept for this run only */ }
                return id;
            }
        }
    }

    public static bool IsValid(string s) => s.Length == 32 && s.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    /// <summary>Adds the device headers to every request the client sends.</summary>
    public static HttpClient Apply(HttpClient http)
    {
        http.DefaultRequestHeaders.Add("X-TSGPS-Device", Id);
        http.DefaultRequestHeaders.Add("X-TSGPS-Device-Name", Name);
        return http;
    }

    /// <summary>Throws with a plain message when PC Telemetry refuses the request, otherwise returns the body.</summary>
    public static async Task<string> ReadAsync(HttpResponseMessage r, CancellationToken ct = default)
    {
        string body = await r.Content.ReadAsStringAsync(ct);
        if (r.StatusCode == HttpStatusCode.Forbidden)
            throw new HttpRequestException(body.Contains("device_removed")
                ? $"TruckSim GPS PC Telemetry has removed this app from its devices. To connect again as a new device, delete {FilePath} and restart the app."
                : "TruckSim GPS PC Telemetry refused the connection (" + body.Trim() + ")", null, r.StatusCode);
        r.EnsureSuccessStatusCode();
        return body;
    }
}
