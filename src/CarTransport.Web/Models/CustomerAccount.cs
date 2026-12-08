using System.ComponentModel.DataAnnotations;

namespace CarTransport.Web.Models;

public sealed class CustomerAccount
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public required string NormalizedEmail { get; set; }
    public string PasswordHash { get; set; } = "";
    public required string ProtectedNrc { get; set; }
    public required string Address { get; set; }
}

public sealed class RegisterCustomerInput
{
    [Required, StringLength(160), Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Required, StringLength(80), Display(Name = "NRC number")]
    public string Nrc { get; set; } = "";

    [Required, Phone, StringLength(40), Display(Name = "Phone number")]
    public string Phone { get; set; } = "";

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    [Required, StringLength(300)]
    public string Address { get; set; } = "";

    [Required, StringLength(256, MinimumLength = 12), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required, Compare(nameof(Password)), DataType(DataType.Password), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed class CustomerLoginInput
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    [Required, StringLength(256), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}
