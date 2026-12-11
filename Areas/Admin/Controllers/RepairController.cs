using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class RepairController(ApplicationDbContext db, UserManager<IdentityUser> users) : Controller
{
    public async Task<IActionResult> Index(int? requestId)
    {
        ViewBag.Technicians = await users.GetUsersInRoleAsync("Technician");
        ViewBag.Requests = await db.StudentRequestForms.Where(x => x.FormType == "Sửa chữa" && x.Status == "Chờ duyệt")
            .Include(x => x.RoomAsset).OrderBy(x => x.CreatedAt).ToListAsync();
        ViewBag.RequestId = requestId;
        return View(await db.RepairWorkOrders.Include(x => x.StudentRequestForm).OrderByDescending(x => x.Id).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTechnician(string? username, string? password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return Failure("Cần nhập tên đăng nhập và mật khẩu.");

        var user = new IdentityUser(username.Trim());
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded) return Failure(string.Join(" ", result.Errors.Select(x => x.Description)));

        var role = await users.AddToRoleAsync(user, "Technician");
        if (!role.Succeeded)
        {
            await users.DeleteAsync(user);
            return Failure("Không thể phân quyền nhân viên kỹ thuật.");
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int requestId, string? technicianId, string? specialty)
    {
        var tech = technicianId == null ? null : await users.FindByIdAsync(technicianId);
        if (tech == null || !await users.IsInRoleAsync(tech, "Technician") || specialty is not ("Điện" or "Nước" or "Mộc" or "Khác"))
            return Failure("Chọn nhân viên kỹ thuật và chuyên môn.");

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var request = await db.StudentRequestForms.FindAsync(requestId);
            if (request?.FormType != "Sửa chữa" || request.Status != "Chờ duyệt")
                return Failure("Đơn báo hỏng không ở trạng thái chờ giao việc.");

            db.RepairWorkOrders.Add(new RepairWorkOrder
            {
                StudentRequestForm = request, TechnicianId = tech.Id, Specialty = specialty
            });
            request.Status = "Đang xử lý";
            request.AdminNote = $"Đã phân công kỹ thuật nhóm {specialty}.";
            request.ReviewedAt = DateTime.Now;
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 })
        {
            return Failure("Đơn báo hỏng vừa được xử lý bởi một thao tác khác.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var work = await db.RepairWorkOrders.Include(x => x.StudentRequestForm).SingleOrDefaultAsync(x => x.Id == id);
        if (work?.Status != "Hoàn thành")
            return Failure("Chỉ đóng công việc đã hoàn thành.");

        work.Status = "Đã đóng";
        work.ClosedAt = DateTime.Now;
        if (work.StudentRequestForm is { } request)
        {
            request.Status = "Đã xử lý";
            request.AdminNote = work.WorkNote;
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Failure(string error)
    {
        TempData["RepairError"] = error;
        return RedirectToAction(nameof(Index));
    }
}
