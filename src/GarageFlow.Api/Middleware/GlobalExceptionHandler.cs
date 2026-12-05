using FluentValidation;
using GarageFlow.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GarageFlow.Api.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, errorCode, title, detail, errors) = MapException(exception);

        if (statusCode >= 500)
        {
            logger.LogError(exception, "Unhandled exception on {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Handled {ErrorCode} ({StatusCode}) on {Method} {Path}: {Detail}",
                errorCode, statusCode, httpContext.Request.Method, httpContext.Request.Path, detail);
        }

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
            Type = $"https://httpstatuses.io/{statusCode}"
        };

        problemDetails.Extensions["errorCode"] = errorCode;
        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        if (errors is not null)
        {
            problemDetails.Extensions["errors"] = errors;
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }

    private static (int StatusCode, string ErrorCode, string Title, string Detail, object? Errors) MapException(Exception exception)
    {
        return exception switch
        {
            ValidationException validationEx => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationError,
                "Dữ liệu đầu vào không hợp lệ",
                "Một hoặc nhiều trường dữ liệu không thỏa mãn điều kiện kiểm tra.",
                validationEx.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())
            ),
            DomainException domainEx => (
                domainEx.StatusCode,
                domainEx.ErrorCode,
                ResolveTitle(domainEx.StatusCode),
                domainEx.Message,
                null
            ),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                ErrorCodes.ConcurrencyConflict,
                "Xung đột cập nhật dữ liệu đồng thời",
                "Bản ghi vừa được người dùng khác cập nhật. Vui lòng tải lại dữ liệu và thử lại.",
                null
            ),
            DbUpdateException dbEx when dbEx.InnerException is PostgresException pgEx => MapPostgresException(pgEx),
            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                ErrorCodes.Unauthorized,
                "Chưa xác thực",
                "Yêu cầu đăng nhập hợp lệ để tiếp tục.",
                null
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                "INTERNAL_SERVER_ERROR",
                "Lỗi hệ thống nội bộ",
                "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.",
                null
            )
        };
    }

    private static (int, string, string, string, object?) MapPostgresException(PostgresException pgEx)
    {
        return pgEx.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => pgEx.ConstraintName switch
            {
                "ux_vehicles_license_plate" => (409, ErrorCodes.DuplicateLicensePlate, "Trùng biển số xe", "Biển số xe đã tồn tại trong hệ thống.", null),
                "ux_vehicles_vin" => (409, ErrorCodes.DuplicateVin, "Trùng số khung VIN", "Số khung VIN đã tồn tại trong hệ thống.", null),
                "ux_parts_sku" => (409, ErrorCodes.DuplicateSku, "Trùng mã SKU", "Mã SKU phụ tùng đã tồn tại trong hệ thống.", null),
                _ => (409, ErrorCodes.DuplicateCode, "Trùng dữ liệu duy nhất", "Mã định danh đã tồn tại trong hệ thống.", null)
            },
            PostgresErrorCodes.CheckViolation => (
                422,
                ErrorCodes.InvalidDomainOperation,
                "Vi phạm ràng buộc dữ liệu",
                "Dữ liệu vi phạm điều kiện bất biến của hệ thống.",
                null
            ),
            PostgresErrorCodes.ForeignKeyViolation => (
                400,
                ErrorCodes.ValidationError,
                "Tham chiếu dữ liệu không hợp lệ",
                "Dữ liệu liên kết không tồn tại hoặc đang được sử dụng.",
                null
            ),
            _ => (500, "DATABASE_ERROR", "Lỗi cơ sở dữ liệu", "Không thể thực hiện thao tác cơ sở dữ liệu.", null)
        };
    }

    private static string ResolveTitle(int statusCode) => statusCode switch
    {
        400 => "Yêu cầu không hợp lệ",
        401 => "Chưa xác thực",
        403 => "Không có quyền truy cập",
        404 => "Không tìm thấy tài nguyên",
        409 => "Xung đột dữ liệu",
        422 => "Vi phạm quy tắc nghiệp vụ",
        _ => "Lỗi xử lý yêu cầu"
    };
}
