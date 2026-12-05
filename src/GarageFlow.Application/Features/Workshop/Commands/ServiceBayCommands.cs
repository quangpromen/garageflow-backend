using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Workshop.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Workshop.Commands;

public sealed record CreateServiceBayCommand(
    string Code,
    string Name,
    BayType BayType,
    int SortOrder) : IRequest<ServiceBayDto>;

public sealed class CreateServiceBayCommandValidator : AbstractValidator<CreateServiceBayCommand>
{
    public CreateServiceBayCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.BayType).IsInEnum();
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class CreateServiceBayCommandHandler(IApplicationDbContext db)
    : IRequestHandler<CreateServiceBayCommand, ServiceBayDto>
{
    public async Task<ServiceBayDto> Handle(CreateServiceBayCommand request, CancellationToken cancellationToken)
    {
        string normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await db.ServiceBays.AnyAsync(b => b.Code == normalizedCode, cancellationToken))
        {
            throw DomainException.Conflict(ErrorCodes.DuplicateCode, $"Mã cầu nâng '{normalizedCode}' đã tồn tại.");
        }

        var bay = ServiceBay.Create(normalizedCode, request.Name, request.BayType, request.SortOrder);
        db.ServiceBays.Add(bay);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceBayDto.FromEntity(bay);
    }
}

public sealed record UpdateServiceBayCommand(
    Guid Id,
    string Name,
    BayType BayType,
    BayStatus Status,
    int SortOrder) : IRequest<ServiceBayDto>;

public sealed class UpdateServiceBayCommandValidator : AbstractValidator<UpdateServiceBayCommand>
{
    public UpdateServiceBayCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.BayType).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateServiceBayCommandHandler(IApplicationDbContext db)
    : IRequestHandler<UpdateServiceBayCommand, ServiceBayDto>
{
    public async Task<ServiceBayDto> Handle(UpdateServiceBayCommand request, CancellationToken cancellationToken)
    {
        var bay = await db.ServiceBays.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        if (bay is null)
        {
            throw DomainException.NotFound($"Không tìm thấy cầu nâng '{request.Id}'.");
        }

        bay.UpdateDetails(request.Name, request.BayType, request.SortOrder);
        if (bay.Status != request.Status)
        {
            bay.SetStatus(request.Status);
        }

        await db.SaveChangesAsync(cancellationToken);

        return ServiceBayDto.FromEntity(bay);
    }
}
