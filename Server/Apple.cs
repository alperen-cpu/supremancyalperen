using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Game.Server;

/// <summary>
/// Takes back the permission "Sign in with Apple" gave the game, which Apple wants when an account is deleted. Needs a key
/// from the developer account: a folder with AuthKey_(number).p8 as Apple hands it out, and takim.txt with the team number.
/// Without them nothing is taken back, and the player is told how to do it.
/// </summary>
sealed class Apple(ILogger<Apple> log)
{
    static readonly string client = typeof(Apple).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "AppleClient").Value;
    static readonly string folder = Environment.GetEnvironmentVariable("SAVAS_APPLE") ?? Path.Combine(AppContext.BaseDirectory, "apple");
    static readonly string apple = Environment.GetEnvironmentVariable("SAVAS_APPLE_ADRES") ?? "https://appleid.apple.com";
    const int Longest = 1024;

    readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 64 * 1024 };

    /// <param name="code">What the sign-in sheet gave the game; good once, for five minutes.</param>
    public async Task<bool> Revoke(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length > Longest) return false;
        try
        {
            string secret = Secret();
            if (secret == null)
            {
                log.LogWarning("Apple anahtarı yok, izin geri alınamadı");
                return false;
            }
            using var traded = await Ask("/auth/token", secret, ("grant_type", "authorization_code"), ("code", code));
            if (!traded.IsSuccessStatusCode)
            {
                log.LogWarning("Apple belgeyi kabul etmedi: {status}", (int)traded.StatusCode);
                return false;
            }
            using var tokens = JsonDocument.Parse(await traded.Content.ReadAsStringAsync());
            using var gone = await Ask("/auth/revoke", secret, ("token", tokens.RootElement.GetProperty("refresh_token").GetString()), ("token_type_hint", "refresh_token"));
            if (!gone.IsSuccessStatusCode) log.LogWarning("Apple izni geri almadı: {status}", (int)gone.StatusCode);
            return gone.IsSuccessStatusCode;
        }
        catch (Exception e)
        {
            log.LogWarning("Apple izni geri alınamadı: {what}", e.GetType().Name);
            return false;
        }
    }

    Task<HttpResponseMessage> Ask(string path, string secret, params (string, string)[] more)
    {
        var form = new Dictionary<string, string> { ["client_id"] = client, ["client_secret"] = secret };
        foreach (var (name, value) in more) form[name] = value;
        return http.PostAsync(apple + path, new FormUrlEncodedContent(form));
    }

    /// <summary>Shows Apple that it is the game who asks, or null without a key.</summary>
    static string Secret()
    {
        string file = Directory.Exists(folder) ? Directory.GetFiles(folder, "AuthKey_*.p8").FirstOrDefault() : null, team = Path.Combine(folder, "takim.txt");
        if (file == null || !File.Exists(team)) return null;
        string number = Path.GetFileNameWithoutExtension(file)["AuthKey_".Length..];
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string Part(object of) => Url(JsonSerializer.SerializeToUtf8Bytes(of));
        string text = Part(new { alg = "ES256", kid = number }) + "." + Part(new { iss = File.ReadAllText(team).Trim(), iat = now, exp = now + 300, aud = "https://appleid.apple.com", sub = client });
        using var key = ECDsa.Create();
        key.ImportFromPem(File.ReadAllText(file));
        return text + "." + Url(key.SignData(Encoding.ASCII.GetBytes(text), HashAlgorithmName.SHA256));
    }

    static string Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
