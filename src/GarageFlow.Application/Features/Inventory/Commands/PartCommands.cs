using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Inventory.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Inventory.Commands;

public sealed record CreatePartCommand(
    string Sku,
    string? OemCode,
    string Name,
    string Category,
    string Unit,
    string? ShelfLocation,
    decimal DefaultSellPrice,
    decimal DefaultVatRate,
    decimal MinStock,
    int DefaultWarrantyMonths,
    int DefaultWarrantyKm) : IRequest<object>;

public sealed class CreatePartCommandValidator : AbstractValidator<CreatePartCommand>
{
    public CreatePartCommandValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(50);
        RuleFor(x => x.OemCode).MaximumLength(60);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.ShelfLocation).MaximumLength(40);
        RuleFor(x => x.DefaultSellPrice).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.DefaultVatRate).Must(r => r is 0m or 8m or 10m)
            .WithMessage("Thuế suất VAT chỉ hỗ trợ 0%, 8% hoặc 10%.");
        RuleFor(x => x.MinStock).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.DefaultWarrantyMonths).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DefaultWarrantyKm).GreaterThanOrEqualTo(0);
    }
}

public sealed class CreatePartCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<CreatePartCommand, object>
{
    public async Task<object> Handle(CreatePartCommand request, CancellationToken cancellationToken)
    {
        string normalizedSku = request.Sku.Trim().ToUpperInvariant();
        if (await db.Parts.AnyAsync(p => p.Sku == normalizedSku, cancellationToken))
        {
            throw DomainException.Conflict(ErrorCodes.DuplicateSku, $"Mã SKU '{normalizedSku}' đã tồn tại.");
        }

        var part = Part.Create(
            normalizedSku,
            request.Name,
            request.Category,
            request.Unit,
            request.DefaultSellPrice,
            request.DefaultVatRate,
            request.MinStock,
            request.DefaultWarrantyMonths,
            request.DefaultWarrantyKm,
            request.OemCode,
            request.ShelfLocation);

        db.Parts.Add(part);
        await db.SaveChangesAsync(cancellationToken);

        return PartDtoMapper.MapForRole(part, currentUser.RoleEnum);
    }
}

public sealed record UpdatePartCommand(
    Guid Id,
    string? OemCode,
    string Name,
    string Category,
    string Unit,
    string? ShelfLocation,
    decimal DefaultSellPrice,
    decimal DefaultVatRate,
    decimal MinStock,
    int DefaultWarrantyMonths,
    int DefaultWarrantyKm,
    bool IsActive) : IRequest<object>;

public sealed class UpdatePartCommandValidator : AbstractValidator<UpdatePartCommand>
{
    public UpdatePartCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.OemCode).MaximumLength(60);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.ShelfLocation).MaximumLength(40);
        RuleFor(x => x.DefaultSellPrice).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.DefaultVatRate).Must(r => r is 0m or 8m or 10m)
            .WithMessage("Thuế suất VAT chỉ hỗ trợ 0%, 8% hoặc 10%.");
        RuleFor(x => x.MinStock).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.DefaultWarrantyMonths).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DefaultWarrantyKm).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdatePartCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdatePartCommand, object>
{
    public async Task<object> Handle(UpdatePartCommand request, CancellationToken cancellationToken)
    {
        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (part is null)
        {
            throw DomainException.NotFound($"Không tìm thấy phụ tùng '{request.Id}'.");
        }

        part.UpdateCatalog(
            request.Name,
            request.Category,
            request.Unit,
            request.DefaultSellPrice,
            request.DefaultVatRate,
            request.MinStock,
            request.DefaultWarrantyMonths,
            request.DefaultWarrantyKm,
            request.OemCode,
            request.ShelfLocation,
            request.IsActive);

        await db.SaveChangesAsync(cancellationToken);

        return PartDtoMapper.MapForRole(part, currentUser.RoleEnum);
    }
}
