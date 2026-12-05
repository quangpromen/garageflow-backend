using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Auth.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Auth.Queries;

public sealed record GetDemoPersonasQuery : IRequest<IReadOnlyList<DemoPersonaDto>>;

public sealed class GetDemoPersonasQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetDemoPersonasQuery, IReadOnlyList<DemoPersonaDto>>
{
    public async Task<IReadOnlyList<DemoPersonaDto>> Handle(GetDemoPersonasQuery request, CancellationToken cancellationToken)
    {
        var demoUsers = await db.Users
            .AsNoTracking()
            .Where(u => u.IsDemoAccount && u.IsActive)
            .ToListAsync(cancellationToken);

        return demoUsers
            .OrderBy(u => u.Role switch
            {
                UserRole.Admin => 0,
                UserRole.ServiceAdvisor => 1,
                UserRole.WarehouseKeeper => 2,
                UserRole.Technician => 3,
                _ => 4
            })
            .Select(u => new DemoPersonaDto(
                u.Username,
                u.FullName,
                u.Role,
                u.Specialty,
                u.DefaultCommissionPercent,
                u.Role switch
                {
                    UserRole.Admin => "Chủ Gara / Giám đốc xưởng - Xem giá vốn, lãi thực, duyệt vượt trần chiết khấu & kiểm toán",
                    UserRole.ServiceAdvisor => "Cố vấn Dịch vụ - Tiếp nhận xe, báo giá DVI, điều phối Kanban & quyết toán",
                    UserRole.WarehouseKeeper => "Thủ kho Phụ tùng - Nhập kho NCC, xuất kho RO, nhận hàng mua ngoài",
                    UserRole.Technician => "Kỹ thuật viên - Thực hiện kỹ thuật & cập nhật tiến độ trên cầu nâng",
                    _ => string.Empty
                }))
            .ToList();
    }
}

public sealed record GetCurrentUserQuery : IRequest<UserProfileDto>;

public sealed class GetCurrentUserQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetCurrentUserQuery, UserProfileDto>
{
    public async Task<UserProfileDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
        {
            throw DomainException.Unauthorized("Phiên đăng nhập không hợp lệ.");
        }

        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId.Value && u.IsActive, cancellationToken);

        if (user is null)
        {
            throw DomainException.Unauthorized("Tài khoản không tồn tại hoặc đã bị khóa.");
        }

        return UserProfileDto.FromEntity(user);
    }
}
