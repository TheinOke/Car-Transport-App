namespace CarTransport.Web.Models;

public sealed class Branch
{
    public int BranchId { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; }
}
