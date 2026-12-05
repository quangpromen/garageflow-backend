using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Suppliers.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Suppliers.Commands;

public sealed record CreateSupplierCommand(
    string? Code,
    string Name,
    string? ContactName,
    string Phone,
    string? TaxCode,
    int PaymentTermDays) : IRequest<SupplierDto>;

public sealed class CreateSupplierCommandValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierCommandValidator()
    {
        RuleFor(x => x.Code).MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactName).MaximumLength(120);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(20);
        RuleFor(x => x.TaxCode).MaximumLength(30);
        RuleFor(x => x.PaymentTermDays).GreaterThanOrEqualTo(0);
    }
}

public sealed class CreateSupplierCommandHandler(IApplicationDbContext db)
    : IRequestHandler<CreateSupplierCommand, SupplierDto>
{
    public async Task<SupplierDto> Handle(CreateSupplierCommand request, CancellationToken cancellationToken)
    {
        string code;
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            int count = await db.Suppliers.CountAsync(cancellationToken);
            code = $"NCC-{(count + 1):D3}";
            while (await db.Suppliers.AnyAsync(s => s.Code == code, cancellationToken))
            {
                count++;
                code = $"NCC-{(count + 1):D3}";
            }
        }
        else
        {
            code = request.Code.Trim().ToUpperInvariant();
            if (await db.Suppliers.AnyAsync(s => s.Code == code, cancellationToken))
            {
                throw DomainException.Conflict(ErrorCodes.DuplicateCode, $"Mã nhà cung cấp '{code}' đã tồn tại.");
            }
        }

        var supplier = Supplier.Create(
            code,
            request.Name,
            request.Phone,
            request.ContactName,
            request.TaxCode,
            request.PaymentTermDays);

        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(cancellationToken);

        return SupplierDto.FromEntity(supplier);
    }
}

public sealed record UpdateSupplierCommand(
    Guid Id,
    string Name,
    string? ContactName,
    string Phone,
    string? TaxCode,
    int PaymentTermDays,
    bool IsActive) : IRequest<SupplierDto>;

public sealed class UpdateSupplierCommandValidator : AbstractValidator<UpdateSupplierCommand>
{
    public UpdateSupplierCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactName).MaximumLength(120);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(20);
        RuleFor(x => x.TaxCode).MaximumLength(30);
        RuleFor(x => x.PaymentTermDays).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateSupplierCommandHandler(IApplicationDbContext db)
    : IRequestHandler<UpdateSupplierCommand, SupplierDto>
{
    public async Task<SupplierDto> Handle(UpdateSupplierCommand request, CancellationToken cancellationToken)
    {
        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (supplier is null)
        {
            throw DomainException.NotFound($"Không tìm thấy nhà cung cấp '{request.Id}'.");
        }

        supplier.Update(
            request.Name,
            request.Phone,
            request.ContactName,
            request.TaxCode,
            request.PaymentTermDays,
            request.IsActive);

        await db.SaveChangesAsync(cancellationToken);

        return SupplierDto.FromEntity(supplier);
    }
}

public sealed record DeleteSupplierCommand(Guid Id) : IRequest;

public sealed class DeleteSupplierCommandHandler(IApplicationDbContext db)
    : IRequestHandler<DeleteSupplierCommand>
{
    public async Task Handle(DeleteSupplierCommand request, CancellationToken cancellationToken)
    {
        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (supplier is null)
        {
            throw DomainException.NotFound($"Không tìm thấy nhà cung cấp '{request.Id}'.");
        }

        if (supplier.CurrentPayableBalance > 0m)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không thể xóa nhà cung cấp đang còn dư nợ phải trả.");
        }

        bool hasReceipts = await db.StockPurchaseReceipts.AnyAsync(r => r.SupplierId == request.Id, cancellationToken);
        if (hasReceipts)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không thể xóa nhà cung cấp đã phát sinh phiếu nhập kho.");
        }

        db.Suppliers.Remove(supplier);
        await db.SaveChangesAsync(cancellationToken);
    }
}
