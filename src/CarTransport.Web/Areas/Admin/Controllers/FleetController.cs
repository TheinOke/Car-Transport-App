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
public sealed partial class FleetController : Controller
{
    private readonly CarTransportDbContext database;

    public FleetController(CarTransportDbContext database) => this.database = database;

    [HttpGet]
    public IActionResult AddCarType() => View(new AddCarTypeInput());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCarType(AddCarTypeInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        database.VehicleTypes.Add(new VehicleType { Name = input.Name.Trim() });
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Name), "That car type already exists.");
            return View(input);
        }
        TempData["Message"] = "Car type added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var vehicles = await database.Vehicles.AsNoTracking()
            .Include(vehicle => vehicle.VehicleType).Include(vehicle => vehicle.VehicleModel).Include(vehicle => vehicle.Branch)
            .OrderBy(vehicle => vehicle.RegistrationNumber).ToListAsync(cancellationToken);
        var drivers = await database.Drivers.AsNoTracking().OrderBy(driver => driver.FullName)
            .ToListAsync(cancellationToken);
        return View(new FleetViewModel(vehicles, drivers));
    }

    [HttpGet]
    public async Task<IActionResult> AddVehicle(CancellationToken cancellationToken) =>
        View(await LoadOptionsAsync(new AddVehicleInput(), cancellationToken));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddVehicle(AddVehicleInput input, CancellationToken cancellationToken)
    {
        await LoadOptionsAsync(input, cancellationToken);
        var model = await database.VehicleModels.SingleOrDefaultAsync(
            row => row.VehicleModelId == input.VehicleModelId && row.IsActive, cancellationToken);
        if (model is null)
        {
            ModelState.AddModelError(nameof(input.VehicleModelId), "Choose a car model.");
        }
        if (!input.Branches.Any(item => item.Value == input.BranchId?.ToString()))
        {
            ModelState.AddModelError(nameof(input.BranchId), "Choose an active branch.");
        }
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        database.Vehicles.Add(new Vehicle
        {
            VehicleTypeId = model!.VehicleTypeId, VehicleModelId = model.VehicleModelId, BranchId = input.BranchId!.Value,
            RegistrationNumber = input.RegistrationNumber.Trim(), PassengerCapacity = input.PassengerCapacity
        });

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.RegistrationNumber), "That registration number already belongs to a vehicle.");
            return View(input);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> LinkModel(int id, CancellationToken cancellationToken)
    {
        var car = await database.Vehicles.FindAsync([id], cancellationToken);
        if (car is null)
        {
            return NotFound();
        }
        if (car.VehicleModelId.HasValue)
        {
            return RedirectToAction(nameof(Index));
        }
        return View(await LoadLinkOptionsAsync(car, new LinkCarModelInput(), cancellationToken));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkModel(int id, LinkCarModelInput input, CancellationToken cancellationToken)
    {
        var car = await database.Vehicles.FindAsync([id], cancellationToken);
        if (car is null)
        {
            return NotFound();
        }
        if (car.VehicleModelId.HasValue)
        {
            return RedirectToAction(nameof(Index));
        }
        await LoadLinkOptionsAsync(car, input, cancellationToken);
        if (!input.VehicleModels.Any(item => item.Value == input.VehicleModelId?.ToString()))
        {
            ModelState.AddModelError(nameof(input.VehicleModelId), "Choose a model in the car's existing type.");
        }
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        await database.Vehicles.Where(row => row.VehicleId == id && row.VehicleModelId == null)
            .ExecuteUpdateAsync(change => change.SetProperty(row => row.VehicleModelId, input.VehicleModelId), cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult AddDriver() => View(new AddDriverInput());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDriver(AddDriverInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        database.Drivers.Add(new Driver { FullName = input.FullName.Trim(), Phone = input.Phone.Trim() });
        await database.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    private async Task<AddVehicleInput> LoadOptionsAsync(AddVehicleInput input, CancellationToken cancellationToken, Vehicle? current = null)
    {
        var currentModel = current?.VehicleModelId;
        var currentBranch = current?.BranchId;
        input.VehicleModels = await database.VehicleModels.Where(row => row.IsActive || row.VehicleModelId == currentModel)
            .OrderBy(row => row.Brand).ThenBy(row => row.Model)
            .Select(row => new SelectListItem(row.Brand + " " + row.Model + " (" + row.VehicleType.Name + ")",
                row.VehicleModelId.ToString())).ToListAsync(cancellationToken);
        input.Branches = await database.Branches.Where(row => row.IsActive || row.BranchId == currentBranch).OrderBy(row => row.Name)
            .Select(row => new SelectListItem(row.Name, row.BranchId.ToString())).ToListAsync(cancellationToken);
        return input;
    }

    private async Task<LinkCarModelInput> LoadLinkOptionsAsync(Vehicle car, LinkCarModelInput input,
        CancellationToken cancellationToken)
    {
        ViewData["RegistrationNumber"] = car.RegistrationNumber;
        input.VehicleModels = await database.VehicleModels.Where(row => row.VehicleTypeId == car.VehicleTypeId && row.IsActive)
            .OrderBy(row => row.Brand).ThenBy(row => row.Model)
            .Select(row => new SelectListItem(row.Brand + " " + row.Model, row.VehicleModelId.ToString()))
            .ToListAsync(cancellationToken);
        return input;
    }
}
