using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.ViewModels;

public sealed class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Nhập mật khẩu hiện tại."), DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập mật khẩu mới."), StringLength(128, MinimumLength = 6,
        ErrorMessage = "Mật khẩu mới phải từ 6 đến 128 ký tự."), DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;
    [Required, Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu xác nhận không khớp."), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
