namespace eShop.Customer.API.Features.Customers;

public record CustomerProfileDto(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? AvatarUrl,
    string? Gender,
    DateOnly? DateOfBirth,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string Status = "ACTIVE",
    string UserType = "CUSTOMER"
)
{
    public static CustomerProfileDto FromEntity(
        Model.Customer c,
        string status = "ACTIVE",
        string userType = "CUSTOMER") => new(
        c.Id,
        c.Email,
        c.FirstName,
        c.LastName,
        c.PhoneNumber,
        c.AvatarUrl,
        c.Gender,
        c.DateOfBirth,
        c.CreatedAt,
        c.UpdatedAt,
        status,
        userType
    );
}
