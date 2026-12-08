namespace CarTransport.Web.Models;

public sealed class Customer
{
    public int CustomerId { get; set; }
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public string? Email { get; set; }
}
