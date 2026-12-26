using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Paying through CliQ (JoPACC sandbox) or PayPal (sandbox). Normal MVC actions that the payment pages call with the
// anti-forgery token (shared/cliq-pay.js). The amount always comes from the database, never from the page.
[Authorize(Roles = AppRoles.Parent)]
[Route("parent/checkout")]
public class CheckoutController(CheckoutService checkout, UserManager<ApplicationUser> userManager) : Controller
{
    // Step 1: send the payment request to JoPACC. kind = subscription (target = family id) or session (target = appointment id).
    [HttpPost("start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start([FromForm] string? kind, [FromForm] string? target, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var result = await checkout.StartAsync(me, kind, target, ct);
        if (result.Attempt == null) return StatusCode(result.Status, result.Error);
        var a = result.Attempt;
        return Json(new
        {
            messageId = a.MessageId,
            instructionId = a.InstructionId,
            amount = a.Amount,
            currency = a.Currency,
            provider = "JoPACC CliQ",
            environment = checkout.EnvironmentName
        });
    }

    // Step 2: ask JoPACC for the status; when it is accepted the payment is recorded.
    [HttpPost("confirm")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm([FromForm] string? messageId, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var result = await checkout.ConfirmAsync(me, messageId, ct);
        if (result.Payment == null) return StatusCode(result.Status, result.Error);
        var p = result.Payment;
        return Json(new
        {
            status = "paid",
            reference = p.Reference,
            method = p.Method,
            amount = p.Amount,
            currency = p.Currency,
            commissionRate = p.CommissionRate * 100,
            commission = p.Commission,
            specialistNet = p.SpecialistNet,
            payoutStatus = p.PayoutStatus,
            paidAt = p.PaidAt?.ToString("o"),
            payerId = p.UserId
        });
    }

    // PayPal is an ordinary form (Views/Parent/_PayPalForm.cshtml): this creates the order and sends the family to PayPal.
    [HttpPost("paypal")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PayPal([FromForm] string? kind, [FromForm] string? target, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        string Address(string action) => Url.Action(action, "Checkout", null, Request.Scheme)!;
        var (result, approve) = await checkout.StartPayPalAsync(me, kind, target, Address(nameof(PayPalReturn)), Address(nameof(PayPalCancel)), ct);
        return approve != null ? Redirect(approve) : Result(new PayPalResult(false, result.Error, kind));
    }

    // PayPal sends the family back here with the order in "token". Only the server's own question to PayPal counts as paid.
    [HttpGet("/Parent/PayPalReturn")]
    public async Task<IActionResult> PayPalReturn(string? token, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var result = await checkout.FinishPayPalAsync(me, token, ct);
        return Result(new PayPalResult(result.Payment != null, result.Error, result.Attempt?.Kind, result.Payment, result.Attempt));
    }

    [HttpGet("/Parent/PayPalCancel")]
    public async Task<IActionResult> PayPalCancel(string? token, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        await checkout.CancelPayPalAsync(me, token, ct);
        return Result(new PayPalResult(false, "You left PayPal before paying. No money was taken.", null));
    }

    // What the page after PayPal shows (Views/Parent/PayPalResult.cshtml).
    public record PayPalResult(bool Paid, string? Error, string? Kind, Payment? Payment = null, PaymentAttempt? Attempt = null);

    private ViewResult Result(PayPalResult model) => View("~/Views/Parent/PayPalResult.cshtml", model);
}
