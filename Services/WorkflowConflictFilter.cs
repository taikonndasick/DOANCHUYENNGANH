using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;

namespace QuanLyKTX.Services;
public sealed class WorkflowConflictFilter : IExceptionFilter
{
    internal static bool IsConflict(Exception exception) =>
        exception.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 };

    public void OnException(ExceptionContext context)
    {
        if (!IsConflict(context.Exception)) return;
        context.Result = new ConflictObjectResult("Dữ liệu vừa được xử lý bởi thao tác khác. Vui lòng tải lại và kiểm tra trạng thái.");
        context.ExceptionHandled = true;
    }
}
