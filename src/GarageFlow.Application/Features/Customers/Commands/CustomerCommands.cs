using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Customers.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Customers.Commands;

public sealed record CreateCustomerCommand(
    string? Code,
    CustomerType CustomerType,
    string FullName,
    string Phone,
    string? Email,
    string? Address,
    string? TaxCode,
    decimal CreditLimit,
    int PaymentTermDays,
    string? Notes) : IRequest<CustomerDto>;

public sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(x => x.Code).MaximumLength(20);
        RuleFor(x => x.CustomerType).IsInEnum();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).MaximumLength(120);
        RuleFor(x => x.Address).MaximumLength(300);
        RuleFor(x => x.TaxCode).MaximumLength(30);
        RuleFor(x => x.TaxCode)
            .NotEmpty()
            .When(x => x.CustomerType == CustomerType.Corporate)
            .WithMessage("Khách hàng doanh nghiệp bắt buộc phải nhập mã số thuế.");
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.PaymentTermDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public sealed class CreateCustomerCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CreateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.RoleEnum != UserRole.Admin && (request.CreditLimit > 0m || request.PaymentTermDays > 0))
        {
            throw DomainException.Forbidden("Chỉ Admin mới có quyền thiết lập hạn mức công nợ và số ngày nợ.");
        }

        string code;
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            int count = await db.Customers.CountAsync(cancellationToken);
            code = $"KH-{(count + 1):D4}";
            while (await db.Customers.AnyAsync(c => c.Code == code, cancellationToken))
            {
                count++;
                code = $"KH-{(count + 1):D4}";
            }
        }
        else
        {
            code = request.Code.Trim().ToUpperInvariant();
            if (await db.Customers.AnyAsync(c => c.Code == code, cancellationToken))
            {
                throw DomainException.Conflict(ErrorCodes.DuplicateCode, $"Mã khách hàng '{code}' đã tồn tại.");
            }
        }

        var customer = Customer.Create(
            code,
            request.CustomerType,
            request.FullName,
            request.Phone,
            request.Email,
            request.Address,
            request.TaxCode,
            request.CreditLimit,
            request.PaymentTermDays,
            request.Notes,
            timeProvider.GetUtcNow());

        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);

        return CustomerDto.FromEntity(customer);
    }
}

public sealed record UpdateCustomerCommand(
    Guid Id,
    CustomerType CustomerType,
    string FullName,
    string Phone,
    string? Email,
    string? Address,
    string? TaxCode,
    decimal CreditLimit,
    int PaymentTermDays,
    string? Notes) : IRequest<CustomerDto>;

public sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CustomerType).IsInEnum();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).MaximumLength(120);
        RuleFor(x => x.Address).MaximumLength(300);
        RuleFor(x => x.TaxCode).MaximumLength(30);
        RuleFor(x => x.TaxCode)
            .NotEmpty()
            .When(x => x.CustomerType == CustomerType.Corporate)
            .WithMessage("Khách hàng doanh nghiệp bắt buộc phải nhập mã số thuế.");
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.PaymentTermDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public sealed class UpdateCustomerCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers
            .Include(c => c.Vehicles)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (customer is null)
        {
            throw DomainException.NotFound($"Không tìm thấy khách hàng '{request.Id}'.");
        }

        bool isCreditPolicyChanged = request.CreditLimit != customer.CreditLimit || request.PaymentTermDays != customer.PaymentTermDays;
        if (isCreditPolicyChanged && currentUser.RoleEnum != UserRole.Admin)
        {
            throw DomainException.Forbidden("Chỉ Admin mới có quyền thay đổi hạn mức công nợ hoặc số ngày nợ.");
        }

        customer.UpdateDetails(
            request.CustomerType,
            request.FullName,
            request.Phone,
            request.Email,
            request.Address,
            request.TaxCode,
            request.Notes);

        if (isCreditPolicyChanged)
        {
            customer.UpdateCreditPolicy(request.CreditLimit, request.PaymentTermDays);
        }

        await db.SaveChangesAsync(cancellationToken);

        return CustomerDto.FromEntity(customer, customer.Vehicles.Count);
    }
}

public sealed record DeleteCustomerCommand(Guid Id) : IRequest;

public sealed class DeleteCustomerCommandHandler(IApplicationDbContext db)
    : IRequestHandler<DeleteCustomerCommand>
{
    public async Task Handle(DeleteCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (customer is null)
        {
            throw DomainException.NotFound($"Không tìm thấy khách hàng '{request.Id}'.");
        }

        if (customer.CurrentReceivableBalance > 0m)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không thể xóa khách hàng đang còn dư nợ.");
        }

        bool hasVehicles = await db.Vehicles.AnyAsync(v => v.CustomerId == request.Id, cancellationToken);
        if (hasVehicles)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không thể xóa khách hàng đã có hồ sơ xe liên kết.");
        }

        bool hasOrders = await db.RepairOrders.AnyAsync(r => r.CustomerId == request.Id, cancellationToken);
        if (hasOrders)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không thể xóa khách hàng đã có lịch sử lệnh sửa chữa.");
        }

        db.Customers.Remove(customer);
        await db.SaveChangesAsync(cancellationToken);
    }
}
