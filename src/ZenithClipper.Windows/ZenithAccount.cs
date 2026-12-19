using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ZenithClipper;

/// <summary>Zenith account sign-in for the Supporter Pack. Same sign-in as the other Zenith apps: the password never
/// leaves this PC, only a key derived from it. The session token is kept in the user's own app data folder.</summary>
static class ZenithAccount
{
    const string Api = "https://accounts.zenithapp.dev/v1";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static string TokenPath => Path.Combine(AppPaths.Root, "account.txt");

    public static bool SignedIn => File.Exists(TokenPath);
    public static string Name { get; private set; } = "";

    public sealed record Status(bool Supporter, string? BuyUrl, string Name);

    public static async Task SignInAsync(string ident, string password, string code = "")
    {
        ident = ident.Trim();
        using var pre = await Post("/prelogin", new() { ["email"] = ident });
        byte[] salt = Convert.FromBase64String(pre.RootElement.GetProperty("salt").GetString() ?? "");
        // PBKDF2-SHA256, 310000 rounds, 64 bytes; the first half proves who you are (matches the account portal)
        byte[] bits = await Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormKC)), salt, 310_000, HashAlgorithmName.SHA256, 64));
        var body = new Dictionary<string, string> { ["email"] = ident, ["auth"] = Convert.ToBase64String(bits, 0, 32), ["device"] = $"ZenithClipper on {Environment.MachineName}" };
        if (code.Trim().Length > 0) body["code"] = code.Trim(); // two-factor sign-in is on for this account
        using var login = await Post("/login", body);
        string token = login.RootElement.GetProperty("token").GetString() ?? throw new AccountException("Sign-in didn't work. Try again.");
        Directory.CreateDirectory(AppPaths.Root);
        File.WriteAllText(TokenPath, token);
    }

    public static void SignOut()
    {
        try { File.Delete(TokenPath); } catch (IOException) { }
        Supporter.Set(false); Name = "";
    }

    /// <summary>Asks the account whether it owns the pack and saves the answer for the editor and engine.
    /// Offline or server trouble keeps the last answer, so a paid pack never disappears because of a bad connection.</summary>
    public static async Task<Status?> CheckAsync()
    {
        if (!SignedIn) return null;
        using var req = new HttpRequestMessage(HttpMethod.Get, Api + "/supporter/clipper");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", File.ReadAllText(TokenPath).Trim());
        using var res = await Http.SendAsync(req);
        if (res.StatusCode == HttpStatusCode.Unauthorized) { SignOut(); throw new AccountException("You were signed out. Sign in again."); }
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        if (!res.IsSuccessStatusCode) throw new AccountException(Error(doc) ?? "Zenith accounts are busy. Try again shortly.");
        bool owned = doc.RootElement.TryGetProperty("supporter", out var s) && s.ValueKind == JsonValueKind.True;
        string? buy = doc.RootElement.TryGetProperty("buy", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() : null;
        Name = doc.RootElement.TryGetProperty("usernames", out var n) && n.ValueKind == JsonValueKind.Array && n.GetArrayLength() > 0 ? n[0].GetString() ?? "" : "";
        Supporter.Set(owned);
        return new Status(owned, buy, Name);
    }

    static async Task<JsonDocument> Post(string path, Dictionary<string, string> body)
    {
        using var content = new StringContent(JsonSerializer.Serialize(body, AccountJson.Default.DictionaryStringString), Encoding.UTF8, "application/json");
        using var res = await Http.PostAsync(Api + path, content);
        var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        if (res.IsSuccessStatusCode) return doc;
        string msg = Error(doc) ?? "Sign-in didn't work. Try again.";
        bool twoFactor = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("twoFactor", out var tf) && tf.ValueKind == JsonValueKind.True;
        doc.Dispose();
        throw new AccountException(msg) { TwoFactor = twoFactor };
    }
    static string? Error(JsonDocument doc) => doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out var e) ? e.GetString() : null;
}

sealed class AccountException(string message) : Exception(message)
{
    /// <summary>The account has two-factor sign-in on and needs the code from the authenticator app</summary>
    public bool TwoFactor { get; init; }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(Dictionary<string, string>))]
sealed partial class AccountJson : System.Text.Json.Serialization.JsonSerializerContext;
