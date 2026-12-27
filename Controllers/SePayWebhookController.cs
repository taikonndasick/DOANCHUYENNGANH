using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QuanLyKTX.Services;

namespace QuanLyKTX.Controllers;

[ApiController, AllowAnonymous, Route("api/payments/sepay")]
public sealed class SePayWebhookController(SePayPayments payments, ILogger<SePayWebhookController> logger) : ControllerBase
{
    [HttpPost("{mode}"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Receive(string mode, [FromBody] SePayWebhook input, CancellationToken ct)
    {
        if (!payments.Ready || !string.Equals(mode, payments.Options.Mode, StringComparison.OrdinalIgnoreCase))
            return StatusCode(503, new { success = false });
        var authenticated = false;
        if (payments.Options.AuthenticationMode == "Hmac")
        {
            if (!Request.Body.CanSeek) return Unauthorized();
            Request.Body.Position = 0;
            using var body = new MemoryStream();
            await Request.Body.CopyToAsync(body, ct);
            authenticated = payments.Options.AuthenticateSignature(Request.Headers["X-SePay-Timestamp"].ToString(),
                Request.Headers["X-SePay-Signature"].ToString(), body.ToArray(), DateTimeOffset.UtcNow);
        }
        else authenticated = payments.Options.Authenticate(Request.Headers.Authorization.ToString());
        if (!authenticated)
        {
            logger.LogWarning("SePay authentication rejected. Configured method: {Method}.", payments.Options.AuthenticationMode);
            return Unauthorized();
        }
        if (input.Id <= 0 || input.TransferAmount < 0 || input.TransferAmount > 9999999999999999m ||
            input.TransferAmount != decimal.Round(input.TransferAmount, 2) ||
            input.TransferType is not ("in" or "out") || input.Content?.Length > 4000 || input.Code?.Length > 200 ||
            input.ReferenceCode?.Length > 100 || input.AccountNumber?.Length > 40 || input.Gateway?.Length > 50)
            return BadRequest(new { success = false });
        try { await payments.Receive(input, ct); }
        catch (Exception ex) when (ex.GetBaseException() is SqlException)
        {
            // No raw payload, account details or authorization in logs.
            logger.LogWarning("SePay transaction {TransactionId}: database operation failed; request can be retried.", input.Id);
            return StatusCode(503, new { success = false });
        }
        // Business mismatches are durably recorded, not transient transport errors.
        return StatusCode(201, new { success = true });
    }
}
