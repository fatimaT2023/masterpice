using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace MasterpieceMVC.Services;

// Talks to the JoPACC Payment Initiation Services (PIS) sandbox: a CliQ payment request and its status.
// Sandbox only: no real money moves. Called from CheckoutService on the server; the browser never calls JoPACC.
public class JoPaccService(HttpClient http, IConfiguration config, ILogger<JoPaccService> logger)
{
    public record Answer(string MessageId, string? InstructionId, string Result, decimal? Amount, string? Currency, string? EndToEnd);

    public class GatewayException(string message) : Exception(message);

    private string InitiationPath => config["JoPacc:InitiationPath"]
        ?? throw new InvalidOperationException("JoPacc:InitiationPath is missing in appsettings.json.");

    public string EnvironmentName => config["JoPacc:Environment"] ?? "Sandbox";

    // POST .../PIS/initiation
    public async Task<Answer> InitiateAsync(decimal amount, string currency, string endToEnd, string note, CancellationToken ct)
    {
        var body = new
        {
            groupHeader = new
            {
                batchBooking = "true",
                numberOfTrx = "1",
                paymentMethod = "DOMESTIC.CLIQ",
                totalTrxAmount = new { amount, currency },
                batchPurpose = "PIS.IPS.Initiation.ecom"
            },
            instructionsInfo = new[]
            {
                new
                {
                    trxAmount = new { amount, currency },
                    identifications = new { endToEnd },
                    remittanceInformation = new { unstructured = new[] { note } }
                }
            }
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, InitiationPath) { Content = JsonContent.Create(body) };
        request.Headers.Add("x-interactions-id", Guid.NewGuid().ToString());
        request.Headers.Add("x-idempotency-key", endToEnd);
        return await SendAsync(request, ct);
    }

    // GET .../PIS/initiation/{messageId}
    public async Task<Answer> StatusAsync(string messageId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, InitiationPath.TrimEnd('/') + "/" + Uri.EscapeDataString(messageId));
        request.Headers.Add("x-interactions-id", Guid.NewGuid().ToString());
        return await SendAsync(request, ct);
    }

    private async Task<Answer> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        string text;
        try
        {
            using var response = await http.SendAsync(request, ct);
            text = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("JoPACC answered {Status}: {Body}", (int)response.StatusCode, Short(text));
                throw new GatewayException("CliQ (JoPACC) did not accept the request.");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "JoPACC could not be reached.");
            throw new GatewayException("We could not reach CliQ (JoPACC). Check the internet connection and try again.");
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var messageId = root.GetProperty("messageId").GetString() ?? throw new KeyNotFoundException("messageId");
            var result = root.TryGetProperty("totalResult", out var r) ? r.GetString() ?? "" : "";
            string? instructionId = null, endToEnd = null, currency = null;
            decimal? amount = null;
            if (root.TryGetProperty("instructionsInfo", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0)
            {
                var first = list[0];
                if (first.TryGetProperty("instructionId", out var i)) instructionId = i.GetString();
                if (first.TryGetProperty("result", out var ir) && ir.GetString() is { Length: > 0 } single) result = single;
                if (first.TryGetProperty("identifications", out var ids) && ids.TryGetProperty("endToEnd", out var e)) endToEnd = e.GetString();
                if (first.TryGetProperty("trxAmount", out var t))
                {
                    if (t.TryGetProperty("amount", out var a))
                        amount = a.ValueKind == JsonValueKind.Number ? a.GetDecimal()
                            : decimal.TryParse(a.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
                    if (t.TryGetProperty("currency", out var c)) currency = c.GetString();
                }
            }
            return new Answer(messageId, instructionId, result, amount, currency, endToEnd);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            logger.LogWarning(ex, "JoPACC sent an answer we could not read: {Body}", Short(text));
            throw new GatewayException("CliQ (JoPACC) sent an answer we could not read.");
        }
    }

    private static string Short(string text) => text.Length > 500 ? text[..500] : text;
}
