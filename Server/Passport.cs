using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Game.Server;

/// <summary>
/// Finds out whose account a player has. The game shows the pass it got from Unity when the player signed in with Apple;
/// Unity itself is asked whether it is good, so the server needs no secret of its own.
/// </summary>
sealed class Passport(ILogger<Passport> log)
{
    static readonly string project = typeof(Passport).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "UnityProject").Value;
    static readonly string unity = Environment.GetEnvironmentVariable("SAVAS_UNITY") ?? "https://player-auth.services.api.unity.com";
    /// <summary>Signing in with these takes a real person; Unity's guests can be made by the thousand.</summary>
    static readonly string[] real = ["apple.com", "apple-game-center", "google.com", "google-play-games"];
    const int Longest = 4096;

    readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 64 * 1024 };

    /// <summary>A hash that stands for the account, or null when the pass is no good.</summary>
    public async Task<string> OwnerOf(string pass)
    {
        try
        {
            if (pass.Length > Longest || pass.Split('.') is not { Length: 3 } parts) return null;
            using var claims = JsonDocument.Parse(Convert.FromBase64String(parts[1].Replace('-', '+').Replace('_', '/').PadRight((parts[1].Length + 3) / 4 * 4, '=')));
            string player = claims.RootElement.GetProperty("sub").GetString();
            // It becomes part of an address.
            if (!Regex.IsMatch(player, "^[A-Za-z0-9_-]{8,64}$")) return null;
            if (!IsOurs(claims.RootElement))
            {
                log.LogWarning("Hesap başka bir oyunun");
                return null;
            }
            using var ask = new HttpRequestMessage(HttpMethod.Get, $"{unity}/v1/users/{player}");
            ask.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pass);
            ask.Headers.Add("ProjectId", project);
            using var answer = await http.SendAsync(ask);
            if (!answer.IsSuccessStatusCode)
            {
                log.LogWarning("Unity hesabı kabul etmedi: {status}", (int)answer.StatusCode);
                return null;
            }
            using var info = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
            if (info.RootElement.GetProperty("id").GetString() != player || !info.RootElement.TryGetProperty("externalIds", out var ways) || ways.ValueKind != JsonValueKind.Array) return null;
            foreach (var way in ways.EnumerateArray())
                if (Array.IndexOf(real, way.GetProperty("providerId").GetString()) >= 0) return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("unity:" + player)));
            return null;
        }
        catch (Exception e)
        {
            // Whatever was wrong with it, the pass is no good; what it said is nobody's business.
            log.LogWarning("Hesap denetlenemedi: {what}", e.GetType().Name);
            return null;
        }
    }

    /// <summary>Unity names the project in one of two places.</summary>
    static bool IsOurs(JsonElement claims)
    {
        if (claims.TryGetProperty("project_id", out var id)) return id.GetString() == project;
        if (!claims.TryGetProperty("aud", out var some)) return false;
        if (some.ValueKind == JsonValueKind.String) return some.GetString().EndsWith(project);
        foreach (var one in some.EnumerateArray()) if (one.GetString() is { } text && text.EndsWith(project)) return true;
        return false;
    }
}
