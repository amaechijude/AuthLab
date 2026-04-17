using AuthLab.Common.Entities;

namespace AuthLab.Common.Data;

public static class CustomAppRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Customer = "Customer";
}

public static class SeedData
{
    private static readonly Guid SuperAdminId = Guid.Parse("019d884e-2c65-721d-a025-4124c7208592");
    private static readonly Guid AdminId = Guid.Parse("019d884f-78f1-7b14-8b0b-79116ef03b82");
    private static readonly Guid ManagerId = Guid.Parse("019d884f-c93c-7500-996a-5af40b07445a");
    private static readonly Guid CustomerId = Guid.Parse("019d8850-60a5-7066-85b2-bc78d43f19d8");

    public static IReadOnlyCollection<Role> Roles =
    [
        new Role
        {
            Id = SuperAdminId,
            Name = CustomAppRoles.SuperAdmin,
            CreateAt = DateTimeOffset.Parse("13-Apr-26 7:32:06 PM +00:00"),
        },
        new Role
        {
            Id = AdminId,
            Name = CustomAppRoles.Admin,
            CreateAt = DateTimeOffset.Parse("13-Apr-26 7:32:06 PM +00:00"),
        },
        new Role
        {
            Id = ManagerId,
            Name = CustomAppRoles.Manager,
            CreateAt = DateTimeOffset.Parse("13-Apr-26 7:32:06 PM +00:00"),
        },
        new Role
        {
            Id = CustomerId,
            Name = CustomAppRoles.Customer,
            CreateAt = DateTimeOffset.Parse("13-Apr-26 7:32:06 PM +00:00"),
        },
    ];
}
