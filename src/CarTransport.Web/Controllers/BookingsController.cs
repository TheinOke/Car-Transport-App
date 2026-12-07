using CarTransport.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace CarTransport.Web.Controllers;

public class BookingsController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        var booking = new BookingDetailsViewModel(
            BookingReference: "BK-0001",
            CustomerName: "Aye Aye",
            Reservations:
            [
                new ReservationRowViewModel("Sedan", "With driver", new TimeOnly(8, 0)),
                new ReservationRowViewModel("SUV", "Self-drive", new TimeOnly(9, 0))
            ]);

        return View(booking);
    }
}
