using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services;

// Talks to the PayPal Orders service (sandbox): create an order, take the approved payment, give it back.
// Sandbox only: no real money moves. Called from CheckoutService on the server; the page never sees the keys.
// The keys are PayPal:ClientId and PayPal:Secret in the user secrets. Without them PayPal is not offered.
public class PayPalService(HttpClient http, IConfiguration config, IMemoryCache cache, ILogger<PayPalService> logger)
{
    public record Order(string Id, string ApproveUrl);
    // Status is COMPLETED only when the money was taken; Reference is our own id, sent when the order was created.
    public record Capture(string? Id, string Status, decimal? Amount, string? Currency, string? Reference);

    public class PayPalException(string message) : Exception(message);

    // PayPal has no Jordanian dinar, so the family is charged in dollars. The dinar is fixed to the dollar.
    public const string Currency = "USD";
    public static decimal ToDollars(decimal jod, IConfiguration config) =>
        Math.Round(jod * config.GetValue("PayPal:UsdPerJod", 1.41m), 2, MidpointRounding.AwayFromZero);

    // Offered only with both keys, and only against the test address: a live address is never used.
    public static bool IsReady(IConfiguration config) =>
        !string.IsNullOrWhiteSpace(config["PayPal:ClientId"]) && !string.IsNullOrWhiteSpace(config["PayPal:Secret"])
        && Uri.TryCreate(config["PayPal:BaseUrl"], UriKind.Absolute, out var address) && IsTestAddress(address);

    private static bool IsTestAddress(Uri address) =>
        address.IsLoopback || (address.Scheme == Uri.UriSchemeHttps && address.Host.EndsWith(".sandbox.paypal.com", StringComparison.OrdinalIgnoreCase));

    public async Task<Order> CreateAsync(decimal dollars, string reference, string note, string returnUrl, string cancelUrl, CancellationToken ct)
    {
        var body = new
        {
            intent = "CAPTURE",
            purchase_units = new[]
            {
                new
                {
                    custom_id = reference,
                    description = note,
                    amount = new { currency_code = Currency, value = dollars.ToString("0.00", CultureInfo.InvariantCulture) }
                }
            },
            payment_source = new
            {
                paypal = new
                {
                    experience_context = new
                    {
                        brand_name = "Rafiq", user_action = "PAY_NOW", shipping_preference = "NO_SHIPPING",
                        return_url = returnUrl, cancel_url = cancelUrl
                    }
                }
            }
        };
        using var answer = await SendAsync(HttpMethod.Post, "/v2/checkout/orders", body, reference, ct);
        return Read(answer, root =>
        {
            var link = root.GetProperty("links").EnumerateArray()
                .First(l => l.GetProperty("rel").GetString() is "payer-action" or "approve").GetProperty("href").GetString()!;
            // The family is only ever sent to PayPal's own test site.
            if (!Uri.TryCreate(link, UriKind.Absolute, out var address) || !(address.IsLoopback || address.Host == "www.sandbox.paypal.com"))
                throw new FormatException("Unexpected approval address.");
            return new Order(root.GetProperty("id").GetString()!, link);
        });
    }

    // Takes the money of an approved order. Asking again returns the same payment, so a reloaded page never pays twice.
    public async Task<Capture> CaptureAsync(string orderId, string reference, CancellationToken ct)
    {
        var path = "/v2/checkout/orders/" + Uri.EscapeDataString(orderId);
        using (var order = await SendAsync(HttpMethod.Get, path, null, null, ct))
        {
            var status = Read(order, root => root.GetProperty("status").GetString());
            if (status == "COMPLETED") return Read(order, CaptureOf);
            if (status != "APPROVED") return new Capture(null, "NOT_APPROVED", null, null, null);
        }
        using var taken = await SendAsync(HttpMethod.Post, path + "/capture", new { }, "take-" + reference, ct);
        return Read(taken, CaptureOf);
    }

    public async Task RefundAsync(string captureId, string reference, CancellationToken ct)
    {
        using var _ = await SendAsync(HttpMethod.Post, "/v2/payments/captures/" + Uri.EscapeDataString(captureId) + "/refund", new { }, "back-" + reference, ct);
    }

    private static Capture CaptureOf(JsonElement root)
    {
        var unit = root.GetProperty("purchase_units")[0];
        var c = unit.GetProperty("payments").GetProperty("captures")[0];
        var amount = c.GetProperty("amount");
        var reference = c.TryGetProperty("custom_id", out var own) || unit.TryGetProperty("custom_id", out own) ? own.GetString() : null;
        return new Capture(c.GetProperty("id").GetString(), c.GetProperty("status").GetString() ?? "",
            decimal.Parse(amount.GetProperty("value").GetString()!, NumberStyles.Number, CultureInfo.InvariantCulture),
            amount.GetProperty("currency_code").GetString(), reference);
    }

    private T Read<T>(JsonDocument answer, Func<JsonElement, T> read)
    {
        try { return read(answer.RootElement); }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        {
            logger.LogWarning(ex, "PayPal sent an answer we could not read.");
            throw new PayPalException("PayPal sent an answer we could not read.");
        }
    }

    // A PayPal access token lasts hours; it is kept in memory until shortly before it ends.
    private async Task<string> TokenAsync(CancellationToken ct)
    {
        const string key = "paypal-token";
        if (cache.TryGetValue(key, out string? kept)) return kept!;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/oauth2/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(config["PayPal:ClientId"]!.Trim() + ":" + config["PayPal:Secret"]!.Trim())));
        using var answer = await ReadAsync(request, ct);
        var (token, seconds) = Read(answer, root => (root.GetProperty("access_token").GetString()!, root.GetProperty("expires_in").GetInt32()));
        cache.Set(key, token, TimeSpan.FromSeconds(Math.Max(1, seconds - 120)));
        return token;
    }

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, object? body, string? requestId, CancellationToken ct)
    {
        if (!IsReady(config)) throw new PayPalException("PayPal is not set up on this site.");
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
        request.Headers.Add("Prefer", "return=representation");
        if (requestId != null) request.Headers.Add("PayPal-Request-Id", requestId);   // the same id never makes a second payment
        if (body != null) request.Content = JsonContent.Create(body);
        return await ReadAsync(request, ct);
    }

    private async Task<JsonDocument> ReadAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            using var response = await http.SendAsync(request, ct);
            var text = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode) return JsonDocument.Parse(text);
            logger.LogWarning("PayPal answered {Status}: {Body}", (int)response.StatusCode, text.Length > 500 ? text[..500] : text);
            throw new PayPalException((int)response.StatusCode == 401 ? "PayPal did not accept the site's keys." : "PayPal did not accept the request.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "PayPal could not be reached.");
            throw new PayPalException("We could not reach PayPal. Check the internet connection and try again.");
        }
    }
}
