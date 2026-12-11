using System.Text.RegularExpressions;

namespace QuanLyKTX.Services;

public static class StudentAcademicYear
{
    // Hai chu so dau la nam nhap hoc (20xx); nam hoc bat dau ngay 01/09.
    public static int? Calculate(string? studentCode, DateOnly date)
    {
        if (studentCode == null || !Regex.IsMatch(studentCode, @"\A[0-9]{10}\z")) return null;
        var admissionYear = 2000 + int.Parse(studentCode.AsSpan(0, 2));
        var academicStartYear = date.Month >= 9 ? date.Year : date.Year - 1;
        return academicStartYear < admissionYear ? null : academicStartYear - admissionYear + 1;
    }

    public static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
}
