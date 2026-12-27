using Microsoft.AspNetCore.Mvc;

namespace QuanLyKTX.Controllers;

public class AccountController : Controller
{
    [HttpGet]
    public IActionResult Login(string? returnUrl = null) =>
        RedirectToAction("Login", "Auth", new { returnUrl });

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Login() => RedirectToActionPreserveMethod("Login", "Auth");
}
