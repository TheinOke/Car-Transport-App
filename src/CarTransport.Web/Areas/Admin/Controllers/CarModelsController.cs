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
public sealed class CarModelsController(CarTransportDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await database.VehicleModels.AsNoTracking().Include(row => row.VehicleType)
            .OrderBy(row => row.Brand).ThenBy(row => row.Model).ToListAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken) =>
        View(await LoadTypesAsync(new AddCarModelInput(), cancellationToken));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AddCarModelInput input, CancellationToken cancellationToken)
    {
        await LoadTypesAsync(input, cancellationToken);
        if (!input.VehicleTypes.Any(item => item.Value == input.VehicleTypeId?.ToString()))
        {
            ModelState.AddModelError(nameof(input.VehicleTypeId), "Choose a car type.");
        }
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        database.VehicleModels.Add(new VehicleModel
        {
            Brand = input.Brand.Trim(), Model = input.Model.Trim(), VehicleTypeId = input.VehicleTypeId!.Value,
            HourlyRate = input.HourlyRate!.Value, DailyRate = input.DailyRate!.Value
        });
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Model), "That brand and model already exists.");
            return View(input);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await FindModelAsync(id, cancellationToken);
        if (model is null)
        {
            return NotFound();
        }
        ViewData["CarModel"] = model.DisplayName;
        return View(await LoadTypesAsync(new AddCarModelInput
        {
            Brand = model.Brand, Model = model.Model, VehicleTypeId = model.VehicleTypeId,
            HourlyRate = model.HourlyRate, DailyRate = model.DailyRate
        }, cancellationToken));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AddCarModelInput input, CancellationToken cancellationToken)
    {
        var model = await FindModelAsync(id, cancellationToken);
        if (model is null)
        {
            return NotFound();
        }
        await LoadTypesAsync(input, cancellationToken);
        if (!input.VehicleTypes.Any(item => item.Value == input.VehicleTypeId?.ToString()))
        {
            ModelState.AddModelError(nameof(input.VehicleTypeId), "Choose a car type.");
        }
        if (input.VehicleTypeId != model.VehicleTypeId && await HasReferencesAsync(id, cancellationToken))
        {
            ModelState.AddModelError(nameof(input.VehicleTypeId), "The car type is locked because this model has cars or reservations.");
        }
        ViewData["CarModel"] = model.DisplayName;
        if (!ModelState.IsValid)
        {
            return View(input);
        }
        model.VehicleTypeId = input.VehicleTypeId!.Value;
        model.Brand = input.Brand.Trim();
        model.Model = input.Model.Trim();
        model.HourlyRate = input.HourlyRate!.Value;
        model.DailyRate = input.DailyRate!.Value;
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Model), "That brand and model already exists.");
            return View(input);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 })
        {
            ModelState.AddModelError(nameof(input.VehicleTypeId), "This model now has cars or reservations.");
            return View(input);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var model = await FindModelAsync(id, cancellationToken);
        return model is null ? NotFound()
            : View("DeleteItem", new DeleteItemViewModel(id, model.DisplayName, "car model", nameof(Delete)));
    }

    [HttpPost, ActionName(nameof(Delete)), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var model = await FindModelAsync(id, cancellationToken);
            if (model is null)
            {
                return NotFound();
            }

            var archive = await HasReferencesAsync(id, cancellationToken);
            if (archive)
            {
                model.IsActive = false;
            }
            else
            {
                database.VehicleModels.Remove(model);
            }
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Message"] = archive
                ? "Car model archived. Existing bookings keep their model and rate."
                : "Car model deleted.";
        }
        catch (SqlException exception) when (exception.Number == 1205)
        {
            TempData["Error"] = "The catalog changed while the model was being removed. Try again.";
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 or 1205 })
        {
            TempData["Error"] = "The model's usage changed while it was being removed. Try again.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id, CancellationToken cancellationToken)
    {
        var model = await FindModelAsync(id, cancellationToken);
        if (model is null)
        {
            return NotFound();
        }
        model.IsActive = true;
        await database.SaveChangesAsync(cancellationToken);
        TempData["Message"] = "Car model restored.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> HasReferencesAsync(int id, CancellationToken cancellationToken) =>
        await database.Vehicles.AnyAsync(row => row.VehicleModelId == id, cancellationToken)
        || await database.VehicleReservations.AnyAsync(row => row.RequestedVehicleModelId == id, cancellationToken);

    private Task<VehicleModel?> FindModelAsync(int id, CancellationToken cancellationToken) =>
        database.VehicleModels.SingleOrDefaultAsync(row => row.VehicleModelId == id, cancellationToken);

    private async Task<AddCarModelInput> LoadTypesAsync(AddCarModelInput input, CancellationToken cancellationToken)
    {
        input.VehicleTypes = await database.VehicleTypes.OrderBy(row => row.Name)
            .Select(row => new SelectListItem(row.Name, row.VehicleTypeId.ToString())).ToListAsync(cancellationToken);
        return input;
    }
}
