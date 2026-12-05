using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.RepairOrders.Commands;

public enum RoMediaTargetCategory
{
    Intake,
    LineItem
}

public sealed record PresignRoMediaUploadResponseDto(
    string ObjectKey,
    string UploadUrl,
    string ContentType,
    DateTimeOffset ExpiresAt);

public sealed record ConfirmedRoMediaDto(
    Guid Id,
    Guid RepairOrderId,
    RoMediaTargetCategory Category,
    IntakeMediaSlot? Slot,
    Guid? RoLineItemId,
    MediaType? MediaType,
    string ObjectKey,
    string Url,
    string ContentType,
    long FileSizeBytes,
    string? Caption,
    DateTimeOffset UploadedAt);

internal static class RoMediaValidationRules
{
    public const long MaxImageSizeBytes = 15L * 1024 * 1024;
    public const long MaxVideoSizeBytes = 50L * 1024 * 1024;

    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/heic"] = ".heic",
        ["video/mp4"] = ".mp4",
        ["video/quicktime"] = ".mov",
        ["video/webm"] = ".webm"
    };

    public static bool IsAllowedContentType(string? contentType)
        => !string.IsNullOrWhiteSpace(contentType) && AllowedContentTypes.ContainsKey(contentType.Trim());

    public static string NormalizeContentType(string contentType)
    {
        string trimmed = contentType.Trim().ToLowerInvariant();
        return trimmed == "image/jpg" ? "image/jpeg" : trimmed;
    }

    public static bool IsValidSizeForContentType(string? contentType, long fileSizeBytes)
    {
        if (fileSizeBytes <= 0 || string.IsNullOrWhiteSpace(contentType))
            return false;

        string normalized = contentType.Trim().ToLowerInvariant();
        if (normalized.StartsWith("video/", StringComparison.Ordinal))
            return fileSizeBytes <= MaxVideoSizeBytes;

        return fileSizeBytes <= MaxImageSizeBytes;
    }

    public static string ResolveExtension(string fileName, string contentType)
    {
        string ext = Path.GetExtension(fileName ?? string.Empty).Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(ext) && ext.Length <= 10 && ext.All(c => c == '.' || char.IsLetterOrDigit(c)))
            return ext;

        return AllowedContentTypes.TryGetValue(contentType.Trim(), out string? mapped) ? mapped : ".bin";
    }
}

public sealed record PresignRoMediaUploadCommand(
    Guid RepairOrderId,
    RoMediaTargetCategory Category,
    IntakeMediaSlot? Slot,
    Guid? RoLineItemId,
    MediaType? MediaType,
    string FileName,
    string ContentType,
    long FileSizeBytes) : IRequest<PresignRoMediaUploadResponseDto>;

public sealed class PresignRoMediaUploadCommandValidator : AbstractValidator<PresignRoMediaUploadCommand>
{
    public PresignRoMediaUploadCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .MaximumLength(60)
            .Must(RoMediaValidationRules.IsAllowedContentType)
            .WithMessage("Định dạng tệp không được hỗ trợ. Chỉ chấp nhận JPEG, PNG, WEBP, HEIC, MP4, MOV, WEBM.");
        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0)
            .Must((cmd, size) => RoMediaValidationRules.IsValidSizeForContentType(cmd.ContentType, size))
            .WithMessage("Dung lượng tệp vượt quá giới hạn cho phép (15MB cho ảnh, 50MB cho video).");
        RuleFor(x => x.Slot)
            .NotNull()
            .IsInEnum()
            .When(x => x.Category == RoMediaTargetCategory.Intake)
            .WithMessage("Ảnh tiếp nhận xe bắt buộc chọn vị trí góc chụp (Slot).");
        RuleFor(x => x.RoLineItemId)
            .NotEmpty()
            .When(x => x.Category == RoMediaTargetCategory.LineItem)
            .WithMessage("Ảnh/video minh chứng lỗi bắt buộc gắn với một hạng mục báo giá.");
        RuleFor(x => x.MediaType)
            .IsInEnum()
            .When(x => x.MediaType.HasValue);
    }
}

public sealed class PresignRoMediaUploadCommandHandler(
    IApplicationDbContext db,
    IObjectStorageService objectStorage,
    TimeProvider timeProvider)
    : IRequestHandler<PresignRoMediaUploadCommand, PresignRoMediaUploadResponseDto>
{
    public async Task<PresignRoMediaUploadResponseDto> Handle(
        PresignRoMediaUploadCommand request,
        CancellationToken cancellationToken)
    {
        bool roExists = await db.RepairOrders
            .AsNoTracking()
            .AnyAsync(r => r.Id == request.RepairOrderId, cancellationToken);

        if (!roExists)
            throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (request.Category == RoMediaTargetCategory.LineItem)
        {
            bool lineExists = await db.RoLineItems
                .AsNoTracking()
                .AnyAsync(li => li.Id == request.RoLineItemId!.Value && li.RepairOrderId == request.RepairOrderId, cancellationToken);

            if (!lineExists)
                throw DomainException.NotFound($"Không tìm thấy hạng mục '{request.RoLineItemId}' thuộc lệnh sửa chữa này.");
        }

        var now = timeProvider.GetUtcNow();
        string normalizedContentType = RoMediaValidationRules.NormalizeContentType(request.ContentType);
        string ext = RoMediaValidationRules.ResolveExtension(request.FileName, normalizedContentType);
        string fileId = UuidV7.NewGuid(now).ToString("N");

        string objectKey = request.Category == RoMediaTargetCategory.Intake
            ? $"ro/{request.RepairOrderId:N}/intake/{request.Slot!.Value.ToString().ToLowerInvariant()}/{fileId}{ext}"
            : $"ro/{request.RepairOrderId:N}/items/{request.RoLineItemId!.Value:N}/{fileId}{ext}";

        var presigned = objectStorage.GeneratePresignedUploadUrl(objectKey, normalizedContentType);
        return new PresignRoMediaUploadResponseDto(
            presigned.ObjectKey,
            presigned.UploadUrl,
            presigned.ContentType,
            presigned.ExpiresAt);
    }
}

public sealed record ConfirmRoMediaUploadCommand(
    Guid RepairOrderId,
    RoMediaTargetCategory Category,
    IntakeMediaSlot? Slot,
    Guid? RoLineItemId,
    MediaType? MediaType,
    string ObjectKey,
    string ContentType,
    long FileSizeBytes,
    string? Caption) : IRequest<ConfirmedRoMediaDto>;

public sealed class ConfirmRoMediaUploadCommandValidator : AbstractValidator<ConfirmRoMediaUploadCommand>
{
    public ConfirmRoMediaUploadCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.ObjectKey)
            .NotEmpty()
            .MaximumLength(300)
            .Must((cmd, key) => !string.IsNullOrWhiteSpace(key) &&
                key.Trim().StartsWith($"ro/{cmd.RepairOrderId:N}/", StringComparison.Ordinal))
            .WithMessage("ObjectKey không thuộc phạm vi lệnh sửa chữa này.");
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .MaximumLength(60)
            .Must(RoMediaValidationRules.IsAllowedContentType)
            .WithMessage("Định dạng tệp không được hỗ trợ.");
        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0)
            .Must((cmd, size) => RoMediaValidationRules.IsValidSizeForContentType(cmd.ContentType, size))
            .WithMessage("Dung lượng tệp vượt quá giới hạn cho phép.");
        RuleFor(x => x.Slot)
            .NotNull()
            .IsInEnum()
            .When(x => x.Category == RoMediaTargetCategory.Intake);
        RuleFor(x => x.RoLineItemId)
            .NotEmpty()
            .When(x => x.Category == RoMediaTargetCategory.LineItem);
        RuleFor(x => x.Caption)
            .MaximumLength(200)
            .When(x => x.Category == RoMediaTargetCategory.Intake);
        RuleFor(x => x.Caption)
            .MaximumLength(250)
            .When(x => x.Category == RoMediaTargetCategory.LineItem);
        RuleFor(x => x.MediaType)
            .IsInEnum()
            .When(x => x.MediaType.HasValue);
    }
}

public sealed class ConfirmRoMediaUploadCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    TimeProvider timeProvider)
    : IRequestHandler<ConfirmRoMediaUploadCommand, ConfirmedRoMediaDto>
{
    public async Task<ConfirmedRoMediaDto> Handle(
        ConfirmRoMediaUploadCommand request,
        CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người tải lên hình ảnh.");

        var ro = await db.RepairOrders
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        var now = timeProvider.GetUtcNow();
        string normalizedKey = request.ObjectKey.Trim();
        string normalizedContentType = RoMediaValidationRules.NormalizeContentType(request.ContentType);
        string? normalizedCaption = string.IsNullOrWhiteSpace(request.Caption) ? null : request.Caption.Trim();

        if (request.Category == RoMediaTargetCategory.Intake)
        {
            var intakeMedia = RoIntakeMedia.Create(
                ro.Id,
                request.Slot!.Value,
                normalizedKey,
                normalizedContentType,
                request.FileSizeBytes,
                actorId,
                now,
                normalizedCaption);

            db.RoIntakeMedia.Add(intakeMedia);
            await db.SaveChangesAsync(cancellationToken);

            return new ConfirmedRoMediaDto(
                intakeMedia.Id,
                ro.Id,
                RoMediaTargetCategory.Intake,
                intakeMedia.Slot,
                null,
                null,
                intakeMedia.ObjectKey,
                objectStorage.GeneratePresignedReadUrl(intakeMedia.ObjectKey),
                intakeMedia.ContentType,
                intakeMedia.FileSizeBytes,
                intakeMedia.Caption,
                intakeMedia.UploadedAt);
        }

        var lineItem = await db.RoLineItems
            .FirstOrDefaultAsync(li => li.Id == request.RoLineItemId!.Value && li.RepairOrderId == ro.Id, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy hạng mục '{request.RoLineItemId}' thuộc lệnh sửa chữa này.");

        var resolvedMediaType = request.MediaType ??
            (normalizedContentType.StartsWith("video/", StringComparison.Ordinal) ? MediaType.Video : MediaType.Image);

        var lineMedia = RoLineItemMedia.Create(
            lineItem.Id,
            resolvedMediaType,
            normalizedKey,
            normalizedContentType,
            now,
            normalizedCaption);

        db.RoLineItemMedia.Add(lineMedia);
        await db.SaveChangesAsync(cancellationToken);

        return new ConfirmedRoMediaDto(
            lineMedia.Id,
            ro.Id,
            RoMediaTargetCategory.LineItem,
            null,
            lineItem.Id,
            lineMedia.MediaType,
            lineMedia.ObjectKey,
            objectStorage.GeneratePresignedReadUrl(lineMedia.ObjectKey),
            lineMedia.ContentType,
            request.FileSizeBytes,
            lineMedia.Caption,
            lineMedia.UploadedAt);
    }
}
