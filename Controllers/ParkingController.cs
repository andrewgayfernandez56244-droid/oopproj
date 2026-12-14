using System.Text;
using DwccParkSys.Models;
using DwccParkSys.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DwccParkSys.Controllers;

[Authorize]
public sealed class ParkingController(ParkingDataStore dataStore) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await dataStore.GetDashboardAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Vehicles(string? search)
    {
        ViewData["Search"] = search;
        return View(await dataStore.GetVehiclesAsync(search));
    }

    [Authorize(Roles = "Admin,Security")]
    [HttpGet]
    public IActionResult NewVehicle() => View("VehicleForm", new VehicleInput());

    [Authorize(Roles = "Admin,Security")]
    [HttpGet]
    public async Task<IActionResult> EditVehicle(Guid id)
    {
        var vehicle = await dataStore.GetVehicleAsync(id);
        if (vehicle is null)
        {
            return NotFound();
        }

        return View("VehicleForm", new VehicleInput
        {
            Id = vehicle.Id,
            PlateNumber = vehicle.PlateNumber,
            VehicleType = vehicle.VehicleType,
            OwnerName = vehicle.OwnerName,
            OwnerType = vehicle.OwnerType
        });
    }

    [Authorize(Roles = "Admin,Security")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveVehicle(VehicleInput input)
    {
        if (!ModelState.IsValid)
        {
            return View("VehicleForm", input);
        }

        try
        {
            await dataStore.SaveVehicleAsync(input);
            TempData["Notice"] = input.Id is null ? "Vehicle registered." : "Vehicle details updated.";
            return RedirectToAction(nameof(Vehicles));
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError("", exception.Message);
            return View("VehicleForm", input);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Slots()
    {
        return View(await dataStore.GetSlotsAsync());
    }

    [Authorize(Roles = "Admin,Security")]
    [HttpGet]
    public async Task<IActionResult> CheckIn()
    {
        ViewBag.Vehicles = (await dataStore.GetVehiclesAsync(null))
            .Where(row => !row.IsParked)
            .Select(row => row.Vehicle)
            .ToList();
        ViewBag.Slots = await dataStore.GetAvailableSlotsAsync();
        return View(new EntryInput());
    }

    [Authorize(Roles = "Admin,Security")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(EntryInput input)
    {
        if (!ModelState.IsValid)
        {
            await PopulateCheckInOptions();
            return View(input);
        }

        try
        {
            await dataStore.CheckInAsync(input.VehicleId!.Value, input.SlotId!.Value);
            TempData["Notice"] = "Vehicle checked in and slot marked occupied.";
            return RedirectToAction(nameof(Slots));
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError("", exception.Message);
            await PopulateCheckInOptions();
            return View(input);
        }
    }

    [Authorize(Roles = "Admin,Security")]
    [HttpGet]
    public async Task<IActionResult> CheckOut()
    {
        return View(await dataStore.GetActiveVisitsAsync());
    }

    [HttpGet]
    public async Task<IActionResult> History(string? search)
    {
        ViewData["Search"] = search;
        return View(await dataStore.GetHistoryAsync(search));
    }

    [Authorize(Roles = "Admin,Security")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckOut(Guid visitId)
    {
        try
        {
            await dataStore.CheckOutAsync(visitId);
            TempData["Notice"] = "Vehicle checked out and slot marked available.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(CheckOut));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Reports(
        string period = "daily",
        DateOnly date = default,
        int year = 0,
        int month = 0)
    {
        return View(await dataStore.GetReportAsync(period, date, year, month));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> ExportReport(
        string period = "daily",
        DateOnly date = default,
        int year = 0,
        int month = 0)
    {
        var report = await dataStore.GetReportAsync(period, date, year, month);
        var csv = new StringBuilder();
        csv.AppendLine("Plate number,Owner,Parking slot,Entry time,Exit time");
        foreach (var visit in report.Visits)
        {
            csv.Append(CsvField(visit.PlateNumber)).Append(',')
                .Append(CsvField(visit.OwnerName)).Append(',')
                .Append(CsvField(visit.SlotCode)).Append(',')
                .Append(CsvField(visit.EntryTime.ToString("yyyy-MM-dd HH:mm:ss zzz"))).Append(',')
                .AppendLine(CsvField(visit.ExitTime?.ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "Still parked"));
        }

        var filename = $"dwcc-parking-{report.Period}-{DateTime.Today:yyyyMMdd}.csv";
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),
            "text/csv; charset=utf-8",
            filename);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Users()
    {
        ViewBag.Users = await dataStore.GetUsersAsync();
        return View(new UserInput());
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(UserInput input)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Users = await dataStore.GetUsersAsync();
            return View("Users", input);
        }

        try
        {
            await dataStore.CreateUserAsync(input);
            TempData["Notice"] = "Account created. Share the temporary password securely and ask the user to change it.";
            return RedirectToAction(nameof(Users));
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError("", exception.Message);
            ViewBag.Users = await dataStore.GetUsersAsync();
            return View("Users", input);
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSlot(SlotInput input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values.SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Enter a valid parking slot code.";
            return RedirectToAction(nameof(Slots));
        }

        try
        {
            await dataStore.AddSlotAsync(input);
            TempData["Notice"] = "Parking slot added.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Slots));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetSlotActive(Guid id, bool isActive)
    {
        try
        {
            await dataStore.SetSlotActiveAsync(id, isActive);
            TempData["Notice"] = isActive ? "Parking slot activated." : "Parking slot deactivated.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Slots));
    }

    private async Task PopulateCheckInOptions()
    {
        ViewBag.Vehicles = (await dataStore.GetVehiclesAsync(null))
            .Where(row => !row.IsParked)
            .Select(row => row.Vehicle)
            .ToList();
        ViewBag.Slots = await dataStore.GetAvailableSlotsAsync();
    }

    private static string CsvField(string value)
    {
        var firstNonWhitespace = value.FirstOrDefault(character => !char.IsWhiteSpace(character));
        var safeValue = firstNonWhitespace is '=' or '+' or '-' or '@'
            ? "'" + value
            : value;
        return "\"" + safeValue.Replace("\"", "\"\"") + "\"";
    }
}
