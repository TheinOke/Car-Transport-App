namespace CarTransport.Web;

public static class PortalAuthentication
{
    public const string PortalScheme = "Portal";
    public const string CustomerScheme = "Customer";
    public const string CustomerRole = "Customer";

    public static bool IsStaffPath(PathString path) =>
        path.StartsWithSegments("/Admin") || path.StartsWithSegments("/BookingSettings");
}
