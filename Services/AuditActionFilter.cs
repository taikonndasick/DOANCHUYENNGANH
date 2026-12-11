using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;
public sealed class AuditActionFilter(IServiceScopeFactory scopeFactory) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var result = await next();
        if (context.HttpContext.Request.Method != "POST" || result.Exception != null) return;
        var status = (result.Result as IStatusCodeActionResult)?.StatusCode ?? context.HttpContext.Response.StatusCode;
        // Metadata only: never serialize passwords, request bodies, files,
        // payment/card fields or student profile data.
        var action = context.RouteData.Values["action"]?.ToString() ?? "ThaoTac";
        var controller = context.RouteData.Values["controller"]?.ToString() ?? "HeThong";
        var account = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ??
            context.HttpContext.Items["AuditAccountId"] as string;
        if (account == null) return;
        var id = context.ActionArguments.TryGetValue("id", out var value) && value is int or long ? value.ToString() : null;
        // Do not flush tracked changes from an action that failed/rolled back.
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.NhatKyHeThongs.Add(new NhatKyHeThong
        {
            MaTaiKhoan = account, HanhDong = action[..Math.Min(100, action.Length)],
            TenBang = controller[..Math.Min(100, controller.Length)], MaBanGhi = id ?? "",
            DuLieuMoiJson = JsonSerializer.Serialize(new { MaTrangThaiHttp = status, DuLieuHopLe = context.ModelState.IsValid })
        });
        await db.SaveChangesAsync();
    }
}
