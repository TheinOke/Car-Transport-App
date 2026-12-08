using System.Data;
using System.Security.Claims;
using CarTransport.Web.Data;
using CarTransport.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CarTransport.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = PortalAuthentication.CustomerRole)]
public sealed class BookingsController(CarTransportDbContext database) : Controller
{
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var bookings = await database.Bookings.AsNoTracking()
            .Where(booking => booking.CustomerId == CustomerId)
            .OrderByDescending(booking => booking.CreatedAtUtc)
            .ThenByDescending(booking => booking.BookingId)
            .Select(booking => new BookingListRowViewModel(
                booking.BookingId, booking.BookingReference, booking.Customer.FullName,
                booking.CreatedAtUtc, booking.Reservations.Count,
                database.BookingSummaries.Where(summary => summary.BookingId == booking.BookingId)
                    .Select(summary => summary.BookingStatus).FirstOrDefault() ?? VehicleReservation.Draft))
            .ToListAsync(cancellationToken);

        return View(bookings);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var booking = await database.Bookings.AsNoTracking()
            .Where(row => row.BookingId == id && row.CustomerId == CustomerId)
            .Select(row => new BookingDetailsViewModel(
                row.BookingReference, row.Customer.FullName, row.CurrencyCode,
                row.Reservations.OrderBy(reservation => reservation.VehicleReservationId)
                    .Select(reservation => new ReservationRowViewModel(
                        reservation.ModelDisplayName ?? reservation.RequestedVehicleType.Name,
                        reservation.ServiceType,
                        reservation.ReservationStatus, reservation.StartsAtUtc,
                        reservation.EndsAtUtc, reservation.BasePrice,
                        reservation.BillingUnit, reservation.BillableUnits, reservation.UnitRate))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

        return booking is null ? NotFound() : View(booking);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var input = new CreateBookingViewModel { DraftId = Guid.NewGuid(), Reservations = [new()] };
        await LoadOptionsAsync(input, cancellationToken);
        return View(input);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBookingViewModel input, CancellationToken cancellationToken)
    {
        if (input.DraftId == Guid.Empty)
        {
            return BadRequest("Reopen the create booking form and try again.");
        }

        var customerId = CustomerId;
        var reference = input.DraftId.ToString("N");
        var existingId = await FindBookingIdAsync(reference, customerId, cancellationToken);
        if (existingId.HasValue)
        {
            return RedirectToAction(nameof(Details), new { id = existingId.Value });
        }

        await using var catalogTransaction = await database.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var models = await LoadOptionsAsync(input, cancellationToken);
        if (input.Reservations.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Add at least one car.");
            input.Reservations.Add(new());
            return View(input);
        }
        for (var index = 0; index < input.Reservations.Count; index++)
        {
            ValidateSelections(input, input.Reservations[index], models, $"Reservations[{index}]");
        }

        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var booking = new Booking
        {
            BookingReference = reference,
            CustomerId = customerId,
            CurrencyCode = "MMK"
        };
        for (var index = 0; index < input.Reservations.Count; index++)
        {
            var reservation = input.Reservations[index];
            try
            {
                var priced = reservation.ToReservation(models[reservation.VehicleModelId!.Value]);
                if (priced is null)
                {
                    ModelState.AddModelError($"Reservations[{index}].EndsAtLocal", "Choose a valid rental period within the supported price range.");
                    continue;
                }
                booking.Reservations.Add(priced);
            }
            catch (ArgumentException)
            {
                ModelState.AddModelError($"Reservations[{index}].StartsAtLocal", "Choose dates and times that exist in Myanmar time.");
            }
        }
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        database.Bookings.Add(booking);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await catalogTransaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Two requests for the same form may arrive before either sees the saved booking.
            await catalogTransaction.RollbackAsync(cancellationToken);
            existingId = await FindBookingIdAsync(reference, customerId, cancellationToken);
            if (!existingId.HasValue)
            {
                return Conflict("Open a new booking form and try again.");
            }

            return RedirectToAction(nameof(Details), new { id = existingId.Value });
        }
        catch (SqlException exception) when (exception.Number == 1205)
        {
            return Conflict("The catalog changed while the booking was being saved. Open a fresh booking form and try again.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 1205 })
        {
            return Conflict("The catalog changed while the booking was being saved. Open a fresh booking form and try again.");
        }

        return RedirectToAction(nameof(Details), new { id = booking.BookingId });
    }

    private Task<int?> FindBookingIdAsync(string reference, int customerId, CancellationToken cancellationToken) =>
        database.Bookings.Where(booking => booking.BookingReference == reference && booking.CustomerId == customerId)
            .Select(booking => (int?)booking.BookingId)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<Dictionary<int, VehicleModel>> LoadOptionsAsync(CreateBookingViewModel input, CancellationToken cancellationToken)
    {
        var models = await database.VehicleModels.AsNoTracking().Where(row => row.IsActive).Include(row => row.VehicleType)
            .OrderBy(row => row.Brand).ThenBy(row => row.Model).ToListAsync(cancellationToken);
        var branches = await database.Branches.AsNoTracking().Where(row => row.IsActive).OrderBy(row => row.Name)
            .ToListAsync(cancellationToken);

        input.VehicleModels = models.Select(row => new SelectListItem(
            $"{row.DisplayName} ({row.VehicleType.Name}) · {row.HourlyRate:N2} MMK/hour · {row.DailyRate:N2} MMK/day",
            row.VehicleModelId.ToString())).ToList();
        input.Branches = branches.Select(row => new SelectListItem(row.Name, row.BranchId.ToString()))
            .ToList();
        return models.ToDictionary(row => row.VehicleModelId);
    }

    private void ValidateSelections(CreateBookingViewModel input, ReservationInput reservation,
        IReadOnlyDictionary<int, VehicleModel> models, string prefix)
    {
        if (reservation.VehicleModelId is int modelId && !models.ContainsKey(modelId))
        {
            ModelState.AddModelError($"{prefix}.{nameof(reservation.VehicleModelId)}", "Choose a car model from the catalog.");
        }

        if (reservation.ServiceType == VehicleReservation.SelfDrive && reservation.BranchId is int branchId
            && !input.Branches.Any(option => option.Value == branchId.ToString()))
        {
            ModelState.AddModelError($"{prefix}.{nameof(reservation.BranchId)}", "Choose an active branch.");
        }
    }
}
