using System.Data;
using CarTransport.Web.Areas.Admin.Models;
using CarTransport.Web.Data;
using CarTransport.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CarTransport.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(CarTransportDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var bookings = await database.Bookings.AsNoTracking()
            .OrderByDescending(row => row.CreatedAtUtc).ThenByDescending(row => row.BookingId)
            .Select(row => new BookingListRowViewModel(row.BookingId, row.BookingReference, row.Customer.FullName,
                row.CreatedAtUtc, row.Reservations.Count,
                database.BookingSummaries.Where(summary => summary.BookingId == row.BookingId)
                    .Select(summary => summary.BookingStatus).FirstOrDefault() ?? VehicleReservation.Draft))
            .ToListAsync(cancellationToken);
        return View(bookings);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var booking = await database.Bookings.AsNoTracking().Where(row => row.BookingId == id)
            .Select(row => new DispatchBooking(row.BookingId, row.BookingReference, row.Customer.FullName, row.CurrencyCode,
                database.BookingSummaries.Where(summary => summary.BookingId == row.BookingId)
                    .Select(summary => summary.BookingStatus).FirstOrDefault() ?? VehicleReservation.Draft,
                database.Payments.Where(payment => payment.BookingId == row.BookingId && payment.RentalExtensionId == null)
                    .Sum(payment => payment.EntryType == "Receipt" ? payment.Amount : -payment.Amount),
                row.Reservations.OrderBy(reservation => reservation.VehicleReservationId)
                    .Select(reservation => new DispatchReservation(reservation.VehicleReservationId,
                        reservation.ModelDisplayName ?? reservation.RequestedVehicleType.Name,
                        reservation.ServiceType, reservation.ReservationStatus,
                        reservation.StartsAtUtc, reservation.EndsAtUtc,
                        reservation.Vehicle == null ? null : reservation.Vehicle.RegistrationNumber,
                        reservation.Driver == null ? null : reservation.Driver.FullName, reservation.BasePrice,
                        reservation.StartedAtUtc, reservation.EndedAtUtc, reservation.ReadyAtUtc))
                    .ToList())).SingleOrDefaultAsync(cancellationToken);
        return booking is null ? NotFound() : View(booking);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Confirm(int id, CancellationToken cancellationToken) =>
        ChangeBookingAsync(id, async booking =>
        {
            var reservations = booking.Reservations.Where(row => row.ReservationStatus != VehicleReservation.Cancelled).ToList();
            if (reservations.Count == 0 || reservations.Any(row => row.ReservationStatus != VehicleReservation.Draft))
            {
                return "Only a draft booking with at least one reservation can be confirmed.";
            }

            foreach (var reservation in reservations)
            {
                if (reservation.Vehicle is not { IsActive: true } car || car.VehicleTypeId != reservation.RequestedVehicleTypeId
                    || (reservation.RequestedVehicleModelId.HasValue && car.VehicleModelId != reservation.RequestedVehicleModelId)
                    || (reservation.BranchId.HasValue && car.BranchId != reservation.BranchId)
                    || reservation.DriverId.HasValue && reservation.Driver is not { IsActive: true }
                    || !await database.Branches.AnyAsync(row => row.BranchId == car.BranchId && row.IsActive, cancellationToken))
                {
                    return "Assign a compatible, active car to every reservation before confirming.";
                }
                if (reservation.BasePrice <= 0)
                {
                    return "Enter a quoted price for each reservation before confirming.";
                }
                await ValidateAvailabilityAsync(reservation,
                    new AssignmentInput { VehicleId = reservation.VehicleId, DriverId = reservation.DriverId }, cancellationToken);
                if (!ModelState.IsValid)
                {
                    return "An assigned car or driver has a schedule conflict. Review the assignments before confirming.";
                }
            }

            var settings = await database.BookingSettings.SingleAsync(row => row.BookingSettingsId == 1, cancellationToken);
            var deposit = decimal.Round(BaseTotal(booking) * settings.DepositPercentage / 100, 2, MidpointRounding.AwayFromZero);
            if (deposit > 99999999999999999.99m)
            {
                return "The required deposit exceeds the largest supported payment amount.";
            }
            if (await BasePaidAsync(booking.BookingId, cancellationToken) < deposit)
            {
                return $"Record the required deposit of {deposit:N2} {booking.CurrencyCode} before confirming.";
            }

            booking.ConfirmedAtUtc = UtcNow();
            booking.DepositPercentageAtConfirmation = settings.DepositPercentage;
            booking.RequiredDepositAmount = deposit;
            foreach (var reservation in reservations)
            {
                reservation.ReservationStatus = VehicleReservation.Confirmed;
                reservation.TurnaroundMinutes = reservation.ServiceType == VehicleReservation.SelfDrive
                    ? settings.SelfDriveTurnaroundMinutes : null;
            }
            return null;
        }, "Booking confirmed.", cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> RecordPayment(int id, decimal amount, Guid submissionId, CancellationToken cancellationToken) =>
        ChangeBookingAsync(id, async booking =>
        {
            if (!ModelState.IsValid || amount <= 0 || amount > 99999999999999999.99m
                || decimal.Round(amount, 2) != amount || submissionId == Guid.Empty)
            {
                return "Enter a positive payment amount with at most two decimal places.";
            }
            if (await database.Payments.AnyAsync(row => row.BookingId == id && row.SubmissionId == submissionId, cancellationToken))
            {
                return null;
            }
            if (amount > BaseTotal(booking) - await BasePaidAsync(id, cancellationToken))
            {
                return "The payment exceeds the outstanding booking balance.";
            }

            database.Payments.Add(new BookingPayment
            {
                BookingId = id, Amount = amount, EntryType = "Receipt", SubmissionId = submissionId
            });
            return null;
        }, "Payment recorded.", cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> ChangeReservation(int id, int reservationId, string operation,
        CancellationToken cancellationToken) =>
        ChangeBookingAsync(id, async booking =>
        {
            var row = booking.Reservations.SingleOrDefault(reservation => reservation.VehicleReservationId == reservationId);
            if (row is null)
            {
                return "This reservation does not belong to the booking.";
            }

            var now = UtcNow();
            switch (operation)
            {
                case "start" when row.ReservationStatus == VehicleReservation.Confirmed:
                    var error = await CheckDepartureAsync(booking, row, now, cancellationToken);
                    if (error is not null)
                    {
                        return error;
                    }
                    row.StartedAtUtc = now;
                    row.ReservationStatus = VehicleReservation.Active;
                    return null;
                case "complete" when row.ReservationStatus == VehicleReservation.Active:
                    row.EndedAtUtc = now;
                    row.ReservationStatus = VehicleReservation.Completed;
                    return null;
                case "cancel" when row.ReservationStatus is VehicleReservation.Draft or VehicleReservation.Confirmed or VehicleReservation.Active:
                    row.ReservationStatus = VehicleReservation.Cancelled;
                    return null;
                case "return" when row.ReservationStatus == VehicleReservation.Cancelled && row.StartedAtUtc.HasValue && !row.EndedAtUtc.HasValue:
                    row.EndedAtUtc = now;
                    return null;
                case "ready" when row.ServiceType == VehicleReservation.SelfDrive && !row.ReadyAtUtc.HasValue
                    && row.EndedAtUtc is DateTime returned && row.TurnaroundMinutes is short turnaround:
                    var bufferStarts = returned > row.EndsAtUtc ? returned : row.EndsAtUtc;
                    if (now < bufferStarts.AddMinutes(turnaround))
                    {
                        return $"The car cannot be marked ready before {MyanmarTime.Format(bufferStarts.AddMinutes(turnaround), "yyyy-MM-dd HH:mm:ss")} Myanmar time.";
                    }
                    var staffName = User.Identity!.Name!;
                    var staff = await database.StaffMembers.OrderBy(member => member.StaffMemberId)
                        .FirstOrDefaultAsync(member => member.FullName == staffName && member.IsActive, cancellationToken);
                    if (staff is null)
                    {
                        staff = new StaffMember { FullName = staffName };
                        database.StaffMembers.Add(staff);
                    }
                    row.ReadyByStaff = staff;
                    row.ReadyAtUtc = now;
                    return null;
                default:
                    return "That action is unavailable for this reservation's current status.";
            }
        }, "Reservation updated.", cancellationToken);

    private async Task<IActionResult> ChangeBookingAsync(int id, Func<Booking, Task<string?>> change,
        string success, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var booking = await database.Bookings.Include(row => row.Reservations).ThenInclude(row => row.Vehicle)
                .Include(row => row.Reservations).ThenInclude(row => row.Driver)
                .SingleOrDefaultAsync(row => row.BookingId == id, cancellationToken);
            if (booking is null)
            {
                return NotFound();
            }

            var error = await change(booking);
            if (error is not null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Message"] = success;
        }
        catch (SqlException exception) when (exception.Number == 1205)
        {
            TempData["Error"] = "Another staff member changed the booking or schedule. Please try again.";
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 1205 or 2601 or 2627 })
        {
            TempData["Error"] = "Another staff member saved a change. Review the booking before trying again.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<string?> CheckDepartureAsync(Booking booking, VehicleReservation reservation, DateTime now,
        CancellationToken cancellationToken)
    {
        if (!booking.Reservations.Any(row => row.StartedAtUtc.HasValue)
            && await BasePaidAsync(booking.BookingId, cancellationToken) < BaseTotal(booking))
        {
            return "Record the full booking balance before the first departure or handover.";
        }

        if (reservation.Vehicle is not { IsActive: true } car
            || !await database.Branches.AnyAsync(row => row.BranchId == car.BranchId && row.IsActive, cancellationToken)
            || await database.VehicleBlocks.AnyAsync(row => row.VehicleId == reservation.VehicleId
                && row.StartsAtUtc <= now && (row.EndsAtUtc == null || row.EndsAtUtc > now), cancellationToken)
            || await database.VehicleReservations.AnyAsync(row => row.VehicleId == reservation.VehicleId
                && row.VehicleReservationId != reservation.VehicleReservationId && row.StartedAtUtc != null
                && (row.EndedAtUtc == null || row.ServiceType == VehicleReservation.SelfDrive && row.ReadyAtUtc == null), cancellationToken))
        {
            return "The assigned car is unavailable or is still awaiting return or readiness sign-off.";
        }

        if (reservation.ServiceType == VehicleReservation.Chauffeured &&
            (reservation.Driver is not { IsActive: true }
                || await database.DriverBlocks.AnyAsync(row => row.DriverId == reservation.DriverId
                    && row.StartsAtUtc <= now && row.EndsAtUtc > now, cancellationToken)
                || await database.VehicleReservations.AnyAsync(row => row.DriverId == reservation.DriverId
                    && row.VehicleReservationId != reservation.VehicleReservationId && row.StartedAtUtc != null
                    && row.EndedAtUtc == null, cancellationToken)))
        {
            return "Assign an available driver before starting this trip.";
        }
        return null;
    }

    private Task<decimal> BasePaidAsync(int bookingId, CancellationToken cancellationToken) =>
        database.Payments.Where(row => row.BookingId == bookingId && row.RentalExtensionId == null)
            .SumAsync(row => row.EntryType == "Receipt" ? row.Amount : -row.Amount, cancellationToken);

    private static decimal BaseTotal(Booking booking) =>
        booking.Reservations.Where(row => row.ReservationStatus != VehicleReservation.Cancelled).Sum(row => row.BasePrice);

    private static DateTime UtcNow()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    }

    [HttpGet]
    public async Task<IActionResult> Assign(int id, CancellationToken cancellationToken)
    {
        var reservation = await database.VehicleReservations.Include(row => row.RequestedVehicleType)
            .Include(row => row.RequestedVehicleModel)
            .SingleOrDefaultAsync(row => row.VehicleReservationId == id, cancellationToken);
        if (reservation is null)
        {
            return NotFound();
        }
        if (!CanAssign(reservation))
        {
            return Conflict("Only draft and confirmed reservations can be assigned.");
        }

        var input = new AssignmentInput
        {
            VehicleId = reservation.VehicleId,
            DriverId = reservation.DriverId,
            BasePrice = reservation.RequestedVehicleModelId == null && reservation.BasePrice > 0 ? reservation.BasePrice : null
        };
        return View(await BuildAssignmentPageAsync(reservation, input, cancellationToken));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, [Bind(Prefix = "Input")] AssignmentInput input,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var reservation = await database.VehicleReservations.Include(row => row.RequestedVehicleType)
                .Include(row => row.RequestedVehicleModel)
                .SingleOrDefaultAsync(row => row.VehicleReservationId == id, cancellationToken);
            if (reservation is null)
            {
                return NotFound();
            }
            if (!CanAssign(reservation))
            {
                return Conflict("Only draft and confirmed reservations can be assigned.");
            }

            var page = await BuildAssignmentPageAsync(reservation, input, cancellationToken);
            if (!page.Vehicles.Any(item => item.Value == input.VehicleId?.ToString()))
            {
                ModelState.AddModelError("Input.VehicleId", "Choose an active car that matches the requested model or type and pickup branch.");
            }
            if (input.DriverId.HasValue && !page.Drivers.Any(item => item.Value == input.DriverId.Value.ToString()))
            {
                ModelState.AddModelError("Input.DriverId", "Choose an active driver for a reservation with driver service.");
            }
            if (input.BasePrice is decimal price && decimal.Round(price, 2) != price)
            {
                ModelState.AddModelError("Input.BasePrice", "Enter a price with at most two decimal places.");
            }
            if (ModelState.IsValid)
            {
                await ValidateAvailabilityAsync(reservation, input, cancellationToken);
            }
            if (!ModelState.IsValid)
            {
                return View(page);
            }

            reservation.VehicleId = input.VehicleId;
            reservation.DriverId = input.DriverId;
            if (reservation.ReservationStatus == VehicleReservation.Draft && reservation.RequestedVehicleModelId == null
                && input.BasePrice.HasValue)
            {
                reservation.BasePrice = input.BasePrice.Value;
            }
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return RedirectToAction(nameof(Details), new { id = reservation.BookingId });
        }
        catch (SqlException exception) when (exception.Number == 1205)
        {
            return Conflict("Another dispatcher changed the schedule. Reload the assignment and try again.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 1205 })
        {
            return Conflict("Another dispatcher changed the schedule. Reload the assignment and try again.");
        }
    }

    private static bool CanAssign(VehicleReservation reservation) =>
        reservation.ReservationStatus is "Draft" or "Confirmed";

    private async Task<AssignmentPage> BuildAssignmentPageAsync(VehicleReservation reservation,
        AssignmentInput input, CancellationToken cancellationToken)
    {
        var booking = await database.Bookings.Where(row => row.BookingId == reservation.BookingId)
            .Select(row => new { row.BookingReference, row.CurrencyCode }).SingleAsync(cancellationToken);
        var branchName = await database.Branches.Where(row => row.BranchId == reservation.BranchId)
            .Select(row => row.Name).SingleOrDefaultAsync(cancellationToken);
        var vehicles = await database.Vehicles.Where(row => row.IsActive
                && row.Branch.IsActive && row.VehicleTypeId == reservation.RequestedVehicleTypeId
                && (reservation.RequestedVehicleModelId == null || row.VehicleModelId == reservation.RequestedVehicleModelId)
                && (reservation.BranchId == null || row.BranchId == reservation.BranchId))
            .OrderBy(row => row.RegistrationNumber)
            .Select(row => new SelectListItem(row.RegistrationNumber, row.VehicleId.ToString()))
            .ToListAsync(cancellationToken);
        var drivers = reservation.ServiceType == VehicleReservation.Chauffeured
            ? await database.Drivers.Where(row => row.IsActive).OrderBy(row => row.FullName)
                .Select(row => new SelectListItem(row.FullName, row.DriverId.ToString())).ToListAsync(cancellationToken)
            : [];
        return new AssignmentPage(reservation, booking.BookingReference, booking.CurrencyCode, branchName,
            vehicles, drivers, input);
    }

    private async Task ValidateAvailabilityAsync(VehicleReservation reservation, AssignmentInput input,
        CancellationToken cancellationToken)
    {
        var turnaround = await database.BookingSettings.Where(row => row.BookingSettingsId == 1)
            .Select(row => row.SelfDriveTurnaroundMinutes).SingleAsync(cancellationToken);
        var bufferedEnd = reservation.ServiceType == VehicleReservation.SelfDrive
            ? reservation.EndsAtUtc.AddMinutes(reservation.TurnaroundMinutes ?? turnaround)
            : reservation.EndsAtUtc;
        var otherReservations = database.VehicleReservations.Where(row =>
            row.VehicleReservationId != reservation.VehicleReservationId &&
            (row.ReservationStatus == "Confirmed" || row.ReservationStatus == "Active" ||
                (row.BookingId == reservation.BookingId && row.ReservationStatus == VehicleReservation.Draft)));

        if (await otherReservations.AnyAsync(row => row.VehicleId == input.VehicleId
                && row.StartsAtUtc < bufferedEnd
                && row.EndsAtUtc.AddMinutes(row.ServiceType == VehicleReservation.SelfDrive
                    ? row.TurnaroundMinutes ?? turnaround : 0) > reservation.StartsAtUtc, cancellationToken)
            || await database.VehicleBlocks.AnyAsync(row => row.VehicleId == input.VehicleId
                && row.StartsAtUtc < bufferedEnd
                && (row.EndsAtUtc == null || row.EndsAtUtc > reservation.StartsAtUtc), cancellationToken))
        {
            ModelState.AddModelError("Input.VehicleId", "The car is unavailable during this reservation or its turnaround.");
        }

        if (input.DriverId is int driverId &&
            (await otherReservations.AnyAsync(row => row.DriverId == driverId
                && row.StartsAtUtc < reservation.EndsAtUtc && row.EndsAtUtc > reservation.StartsAtUtc, cancellationToken)
            || await database.DriverBlocks.AnyAsync(row => row.DriverId == driverId
                && row.StartsAtUtc < reservation.EndsAtUtc && row.EndsAtUtc > reservation.StartsAtUtc, cancellationToken)))
        {
            ModelState.AddModelError("Input.DriverId", "The driver is unavailable during this reservation.");
        }
    }
}
