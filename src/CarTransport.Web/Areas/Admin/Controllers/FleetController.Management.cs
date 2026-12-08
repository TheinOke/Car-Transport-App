using System.Data;
using CarTransport.Web.Areas.Admin.Models;
using CarTransport.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CarTransport.Web.Areas.Admin.Controllers;

public sealed partial class FleetController
{
    [HttpGet]
    public async Task<IActionResult> EditVehicle(int id, CancellationToken cancellationToken)
    {
        var car = await database.Vehicles.FindAsync([id], cancellationToken);
        if (car is null)
        {
            return NotFound();
        }
        return View(await LoadOptionsAsync(new AddVehicleInput
        {
            RegistrationNumber = car.RegistrationNumber, BranchId = car.BranchId,
            PassengerCapacity = car.PassengerCapacity, VehicleModelId = car.VehicleModelId
        }, cancellationToken, car));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditVehicle(int id, AddVehicleInput input, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var car = await database.Vehicles.FindAsync([id], cancellationToken);
            if (car is null)
            {
                return NotFound();
            }

            await LoadOptionsAsync(input, cancellationToken, car);
            if (!input.Branches.Any(item => item.Value == input.BranchId?.ToString()))
            {
                ModelState.AddModelError(nameof(input.BranchId), "Choose an active branch.");
            }

            VehicleModel? selectedModel = null;
            if (input.VehicleModelId is int modelId)
            {
                selectedModel = await database.VehicleModels.SingleOrDefaultAsync(
                    row => row.VehicleModelId == modelId && (row.IsActive || row.VehicleModelId == car.VehicleModelId), cancellationToken);
            }
            if (selectedModel is null && (input.VehicleModelId.HasValue || car.VehicleModelId.HasValue))
            {
                ModelState.AddModelError(nameof(input.VehicleModelId), "Choose a model from the catalog.");
            }

            if ((car.VehicleModelId != input.VehicleModelId || car.BranchId != input.BranchId)
                && await database.VehicleReservations.AnyAsync(row => row.VehicleId == id
                    && (row.ReservationStatus == VehicleReservation.Draft || row.ReservationStatus == VehicleReservation.Confirmed
                        || row.ReservationStatus == VehicleReservation.Active || row.StartedAtUtc != null
                            && (row.EndedAtUtc == null || row.ServiceType == VehicleReservation.SelfDrive && row.ReadyAtUtc == null)),
                        cancellationToken))
            {
                ModelState.AddModelError(string.Empty, "Reassign the car's current bookings before changing its model or branch.");
            }
            if (!ModelState.IsValid)
            {
                return View(input);
            }

            car.RegistrationNumber = input.RegistrationNumber.Trim();
            car.BranchId = input.BranchId!.Value;
            car.PassengerCapacity = input.PassengerCapacity;
            car.VehicleModelId = selectedModel?.VehicleModelId;
            car.VehicleTypeId = selectedModel?.VehicleTypeId ?? car.VehicleTypeId;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
            {
                ModelState.AddModelError(nameof(input.RegistrationNumber), "That registration number already belongs to a vehicle.");
                return View(input);
            }

            TempData["Message"] = "Car updated.";
            return RedirectToAction(nameof(Index));
        }
        catch (SqlException exception) when (exception.Number == 1205)
        {
            TempData["Error"] = "The fleet or schedule changed. Reopen the car and try again.";
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 1205 })
        {
            TempData["Error"] = "The fleet or schedule changed. Reopen the car and try again.";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> EditDriver(int id, CancellationToken cancellationToken)
    {
        var driver = await database.Drivers.FindAsync([id], cancellationToken);
        return driver is null ? NotFound() : View(new AddDriverInput { FullName = driver.FullName, Phone = driver.Phone });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditDriver(int id, AddDriverInput input, CancellationToken cancellationToken)
    {
        var driver = await database.Drivers.FindAsync([id], cancellationToken);
        if (driver is null)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        driver.FullName = input.FullName.Trim();
        driver.Phone = input.Phone.Trim();
        await database.SaveChangesAsync(cancellationToken);
        TempData["Message"] = "Driver updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> DeleteVehicle(int id, CancellationToken cancellationToken)
    {
        var car = await database.Vehicles.FindAsync([id], cancellationToken);
        return car is null ? NotFound()
            : View("DeleteItem", new DeleteItemViewModel(id, car.RegistrationNumber, "car", nameof(DeleteVehicle)));
    }

    [HttpPost, ActionName(nameof(DeleteVehicle)), ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteVehicleConfirmed(int id, CancellationToken cancellationToken) =>
        RemoveFleetItemAsync(async () =>
        {
            var car = await database.Vehicles.FindAsync([id], cancellationToken);
            if (car is null)
            {
                return NotFound();
            }

            var reservations = database.VehicleReservations.Where(row => row.VehicleId == id);
            if (await reservations.AnyAsync(row => row.ReservationStatus == VehicleReservation.Confirmed
                || row.ReservationStatus == VehicleReservation.Active || row.StartedAtUtc != null
                    && (row.EndedAtUtc == null || row.ServiceType == VehicleReservation.SelfDrive && row.ReadyAtUtc == null),
                cancellationToken))
            {
                TempData["Error"] = "Reassign confirmed bookings and finish any current handover or return before deleting this car.";
                return RedirectToAction(nameof(Index));
            }

            var archive = await reservations.AnyAsync(cancellationToken)
                || await database.VehicleBlocks.AnyAsync(row => row.VehicleId == id, cancellationToken);
            if (archive)
            {
                car.IsActive = false;
            }
            else
            {
                database.Vehicles.Remove(car);
            }
            TempData["Message"] = archive ? "Car archived. Its history was kept." : "Car deleted.";
            return RedirectToAction(nameof(Index));
        }, cancellationToken);

    [HttpGet]
    public async Task<IActionResult> DeleteDriver(int id, CancellationToken cancellationToken)
    {
        var driver = await database.Drivers.FindAsync([id], cancellationToken);
        return driver is null ? NotFound()
            : View("DeleteItem", new DeleteItemViewModel(id, driver.FullName, "driver", nameof(DeleteDriver)));
    }

    [HttpPost, ActionName(nameof(DeleteDriver)), ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteDriverConfirmed(int id, CancellationToken cancellationToken) =>
        RemoveFleetItemAsync(async () =>
        {
            var driver = await database.Drivers.FindAsync([id], cancellationToken);
            if (driver is null)
            {
                return NotFound();
            }

            var reservations = database.VehicleReservations.Where(row => row.DriverId == id);
            if (await reservations.AnyAsync(row => row.ReservationStatus == VehicleReservation.Confirmed
                || row.ReservationStatus == VehicleReservation.Active || row.StartedAtUtc != null && row.EndedAtUtc == null,
                cancellationToken))
            {
                TempData["Error"] = "Reassign confirmed bookings and finish any current trip before deleting this driver.";
                return RedirectToAction(nameof(Index));
            }

            var archive = await reservations.AnyAsync(cancellationToken)
                || await database.DriverBlocks.AnyAsync(row => row.DriverId == id, cancellationToken);
            if (archive)
            {
                driver.IsActive = false;
            }
            else
            {
                database.Drivers.Remove(driver);
            }
            TempData["Message"] = archive ? "Driver archived. Their history was kept." : "Driver deleted.";
            return RedirectToAction(nameof(Index));
        }, cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreVehicle(int id, CancellationToken cancellationToken)
    {
        var car = await database.Vehicles.FindAsync([id], cancellationToken);
        if (car is null)
        {
            return NotFound();
        }
        car.IsActive = true;
        await database.SaveChangesAsync(cancellationToken);
        TempData["Message"] = "Car restored.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreDriver(int id, CancellationToken cancellationToken)
    {
        var driver = await database.Drivers.FindAsync([id], cancellationToken);
        if (driver is null)
        {
            return NotFound();
        }
        driver.IsActive = true;
        await database.SaveChangesAsync(cancellationToken);
        TempData["Message"] = "Driver restored.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> RemoveFleetItemAsync(Func<Task<IActionResult>> remove, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var result = await remove();
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (SqlException exception) when (exception.Number == 1205)
        {
            TempData.Remove("Message");
            TempData["Error"] = "The schedule changed while this record was being removed. Try again.";
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 or 1205 })
        {
            TempData.Remove("Message");
            TempData["Error"] = "This record's usage changed while it was being removed. Try again.";
        }
        return RedirectToAction(nameof(Index));
    }
}
