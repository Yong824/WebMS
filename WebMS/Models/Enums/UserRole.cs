namespace WebMS.Models.Enums;

public enum UserRole
{
    Customer = 0,
    Admin = 1
}

public static class UserRoleExtensions
{
    public static string ToString(this UserRole role) => role switch
    {
        UserRole.Customer => "Customer",
        UserRole.Admin => "Admin",
        _ => "Customer"
    };
}