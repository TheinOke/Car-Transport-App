using CarTransport.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarTransport.Web.Controllers;

[Authorize(Roles = "Admin")]
public sealed class BookingSettingsController(CarTransportDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var settings = await database.BookingSettings.AsNoTracking()
            .SingleOrDefaultAsync(row => row.BookingSettingsId == 1, cancellationToken);

        return settings is null ? NotFound("Booking settings were not found.") : View(settings);
    }
}
