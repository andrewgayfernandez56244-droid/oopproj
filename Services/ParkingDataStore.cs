using System.Text.Json;
using DwccParkSys.Models;
using Microsoft.AspNetCore.Identity;

namespace DwccParkSys.Services;

public sealed class ParkingDataStore
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly IPasswordHasher<OperatorAccount> _passwordHasher;

    public ParkingDataStore(
        IWebHostEnvironment environment,
        IPasswordHasher<OperatorAccount> passwordHasher)
    {
        _filePath = Path.Combine(environment.ContentRootPath, "App_Data", "parksys-data.json");
        _passwordHasher = passwordHasher;
    }

    public async Task InitializeAsync()
    {
        await Gate.WaitAsync();
        try
        {
            if (File.Exists(_filePath))
            {
                var existingData = await LoadAsync();
                if (existingData.SampleDataVersion < 1)
                {
                    SeedSampleData(existingData);
                    await SaveAsync(existingData);
                }
                return;
            }

            var data = new ParkingData();
            data.Users.Add(CreateAccount("admin@dwcc.edu.ph", "DWCC Administrator", "Admin", "Admin123!"));
            data.Users.Add(CreateAccount("security@dwcc.edu.ph", "Campus Security", "Security", "Security123!"));
            for (var number = 1; number <= 24; number++)
            {
                data.Slots.Add(new ParkingSlotRecord
                {
                    Id = Guid.NewGuid(),
                    Code = $"P-{number:00}",
                    IsActive = true
                });
            }

            SeedSampleData(data);

            await SaveAsync(data);
        }
        finally
        {
            Gate.Release();
        }
    }

    private void SeedSampleData(ParkingData data)
    {
            data.SampleDataVersion = 1;
            var now = DateTimeOffset.Now;
            var sampleVehicles = new[]
            {
                ("ABC 1001", "Sedan", "Juan Dela Cruz", "Student"),
                ("ABC 1002", "Motorcycle", "Maria Santos", "Student"),
                ("XYZ 2020", "SUV", "Carlos Reyes", "Faculty/Staff"),
                ("DWCC 88", "Van", "Camille Garcia", "Faculty/Staff"),
                ("VIS 101", "Sedan", "Visitor One", "Visitor"),
                ("VIS 102", "Pickup", "Visitor Two", "Visitor"),
                ("MTR 3003", "Motorcycle", "Andrea Lopez", "Student"),
                ("ABC 4004", "Sedan", "Mark Villanueva", "Faculty/Staff")
            };

            foreach (var (plate, vehicleType, ownerName, ownerType) in sampleVehicles)
            {
                if (data.Vehicles.Any(vehicle =>
                        string.Equals(vehicle.PlateNumber, plate, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                data.Vehicles.Add(new VehicleRecord
                {
                    Id = Guid.NewGuid(),
                    PlateNumber = plate,
                    VehicleType = vehicleType,
                    OwnerName = ownerName,
                    OwnerType = ownerType,
                    RegisteredAt = now.AddDays(-30)
                });
            }

            var activeSamples = new[]
            {
                "ABC 1001",
                "ABC 1002",
                "XYZ 2020",
                "DWCC 88",
                "VIS 101"
            };

            for (var index = 0; index < activeSamples.Length; index++)
            {
                var vehicle = data.Vehicles.FirstOrDefault(item =>
                    string.Equals(item.PlateNumber, activeSamples[index], StringComparison.OrdinalIgnoreCase));
                var slot = data.Slots.FirstOrDefault(item =>
                    item.Code == $"P-{index + 1:00}" && item.IsActive);
                if (vehicle is null
                    || slot is null
                    || data.Visits.Any(visit => visit.ExitTime is null
                        && (visit.VehicleId == vehicle.Id || visit.SlotId == slot.Id)))
                {
                    continue;
                }

                data.Visits.Add(new ParkingVisit
                {
                    Id = Guid.NewGuid(),
                    VehicleId = vehicle.Id,
                    SlotId = slot.Id,
                    EntryTime = now.AddMinutes(-(75 - index * 12))
                });
            }

            var completedEntries = new[]
            {
                (Plate: "VIS 102", SlotCode: "P-06", EntryHoursAgo: 6, ExitMinutesAgo: 300),
                (Plate: "MTR 3003", SlotCode: "P-07", EntryHoursAgo: 4, ExitMinutesAgo: 195),
                (Plate: "ABC 4004", SlotCode: "P-08", EntryHoursAgo: 28, ExitMinutesAgo: 1620),
                (Plate: "ABC 1001", SlotCode: "P-09", EntryHoursAgo: 30, ExitMinutesAgo: 1740),
                (Plate: "XYZ 2020", SlotCode: "P-10", EntryHoursAgo: 180, ExitMinutesAgo: 10680)
            };

            foreach (var sample in completedEntries)
            {
                var vehicle = data.Vehicles.FirstOrDefault(item =>
                    string.Equals(item.PlateNumber, sample.Plate, StringComparison.OrdinalIgnoreCase));
                var slot = data.Slots.FirstOrDefault(item => item.Code == sample.SlotCode && item.IsActive);
                if (vehicle is null || slot is null)
                {
                    continue;
                }

                var entryTime = now.AddHours(-sample.EntryHoursAgo);
                data.Visits.Add(new ParkingVisit
                {
                    Id = Guid.NewGuid(),
                    VehicleId = vehicle.Id,
                    SlotId = slot.Id,
                    EntryTime = entryTime,
                    ExitTime = now.AddMinutes(-sample.ExitMinutesAgo)
                });
            }
    }

    public async Task<OperatorAccount?> AuthenticateAsync(string username, string password)
    {
        return await ReadAsync(data =>
        {
            var account = data.Users.FirstOrDefault(user =>
                string.Equals(user.Username, username.Trim(), StringComparison.OrdinalIgnoreCase));
            if (account is null)
            {
                return null;
            }

            var result = _passwordHasher.VerifyHashedPassword(account, account.PasswordHash, password);
            return result == PasswordVerificationResult.Failed ? null : account;
        });
    }

    public async Task<DashboardViewModel> GetDashboardAsync()
    {
        return await ReadAsync(data =>
        {
            var activeVisits = data.Visits.Where(visit => visit.ExitTime is null).ToList();
            var activeSlots = data.Slots.Where(slot => slot.IsActive).ToList();
            return new DashboardViewModel
            {
                TotalSlots = activeSlots.Count,
                OccupiedSlots = activeVisits.Count,
                AvailableSlots = activeSlots.Count - activeVisits.Count,
                RegisteredVehicles = data.Vehicles.Count,
                RecentActivity = ToRows(data, data.Visits
                    .OrderByDescending(visit => visit.EntryTime)
                    .Take(8))
            };
        });
    }

    public async Task<IReadOnlyList<VehicleRow>> GetVehiclesAsync(string? search)
    {
        return await ReadAsync(data =>
        {
            var normalizedSearch = search?.Trim();
            return data.Vehicles
                .Where(vehicle => string.IsNullOrEmpty(normalizedSearch)
                    || vehicle.PlateNumber.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)
                    || vehicle.OwnerName.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase))
                .OrderBy(vehicle => vehicle.PlateNumber)
                .Select(vehicle =>
                {
                    var activeVisit = data.Visits.FirstOrDefault(visit =>
                        visit.VehicleId == vehicle.Id && visit.ExitTime is null);
                    return new VehicleRow(
                        vehicle,
                        activeVisit is not null,
                        activeVisit is null
                            ? null
                            : data.Slots.FirstOrDefault(slot => slot.Id == activeVisit.SlotId)?.Code);
                })
                .ToList();
        });
    }

    public async Task<VehicleRecord?> GetVehicleAsync(Guid id)
    {
        return await ReadAsync(data => data.Vehicles.FirstOrDefault(vehicle => vehicle.Id == id));
    }

    public async Task SaveVehicleAsync(VehicleInput input)
    {
        await UpdateAsync(data =>
        {
            var plate = NormalizePlate(input.PlateNumber);
            if (plate.Length is < 2 or > 12)
            {
                throw new InvalidOperationException("Enter a plate number between 2 and 12 characters.");
            }

            if (data.Vehicles.Any(vehicle => vehicle.Id != input.Id
                    && string.Equals(vehicle.PlateNumber, plate, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("A vehicle with that plate number is already registered.");
            }

            var ownerType = input.OwnerType.Trim();
            if (ownerType is not ("Student" or "Faculty/Staff" or "Visitor"))
            {
                throw new InvalidOperationException("Choose a valid owner category.");
            }

            var vehicleType = input.VehicleType.Trim();
            var ownerName = input.OwnerName.Trim();
            if (vehicleType.Length == 0 || ownerName.Length == 0)
            {
                throw new InvalidOperationException("Vehicle type and owner name are required.");
            }

            if (input.Id is Guid id)
            {
                var existing = data.Vehicles.FirstOrDefault(vehicle => vehicle.Id == id)
                    ?? throw new InvalidOperationException("The vehicle could not be found.");
                existing.PlateNumber = plate;
                existing.VehicleType = vehicleType;
                existing.OwnerName = ownerName;
                existing.OwnerType = ownerType;
            }
            else
            {
                data.Vehicles.Add(new VehicleRecord
                {
                    Id = Guid.NewGuid(),
                    PlateNumber = plate,
                    VehicleType = vehicleType,
                    OwnerName = ownerName,
                    OwnerType = ownerType,
                    RegisteredAt = DateTimeOffset.Now
                });
            }
        });
    }

    public async Task<IReadOnlyList<SlotRow>> GetSlotsAsync()
    {
        return await ReadAsync(data => data.Slots
            .OrderBy(slot => slot.Code)
            .Select(slot =>
            {
                var visit = data.Visits.FirstOrDefault(item =>
                    item.SlotId == slot.Id && item.ExitTime is null);
                return new SlotRow(
                    slot,
                    visit is null ? null : data.Vehicles.FirstOrDefault(vehicle => vehicle.Id == visit.VehicleId)?.PlateNumber);
            })
            .ToList());
    }

    public async Task<IReadOnlyList<VehicleRecord>> GetParkedVehiclesAsync()
    {
        return await ReadAsync(data => data.Visits
            .Where(visit => visit.ExitTime is null)
            .Select(visit => data.Vehicles.First(vehicle => vehicle.Id == visit.VehicleId))
            .OrderBy(vehicle => vehicle.PlateNumber)
            .ToList());
    }

    public async Task<IReadOnlyList<ParkingSlotRecord>> GetAvailableSlotsAsync()
    {
        return await ReadAsync(data =>
        {
            var occupied = data.Visits.Where(visit => visit.ExitTime is null)
                .Select(visit => visit.SlotId)
                .ToHashSet();
            return data.Slots.Where(slot => slot.IsActive && !occupied.Contains(slot.Id))
                .OrderBy(slot => slot.Code)
                .ToList();
        });
    }

    public async Task CheckInAsync(Guid vehicleId, Guid slotId)
    {
        await UpdateAsync(data =>
        {
            if (!data.Vehicles.Any(vehicle => vehicle.Id == vehicleId))
            {
                throw new InvalidOperationException("Select a registered vehicle.");
            }

            if (data.Visits.Any(visit => visit.VehicleId == vehicleId && visit.ExitTime is null))
            {
                throw new InvalidOperationException("This vehicle is already checked in.");
            }

            var slot = data.Slots.FirstOrDefault(item => item.Id == slotId && item.IsActive)
                ?? throw new InvalidOperationException("Choose an active parking slot.");
            if (data.Visits.Any(visit => visit.SlotId == slot.Id && visit.ExitTime is null))
            {
                throw new InvalidOperationException("That slot is no longer available. Refresh and choose another.");
            }

            data.Visits.Add(new ParkingVisit
            {
                Id = Guid.NewGuid(),
                VehicleId = vehicleId,
                SlotId = slotId,
                EntryTime = DateTimeOffset.Now
            });
        });
    }

    public async Task CheckOutAsync(Guid visitId)
    {
        await UpdateAsync(data =>
        {
            var visit = data.Visits.FirstOrDefault(item => item.Id == visitId && item.ExitTime is null)
                ?? throw new InvalidOperationException("The active parking session could not be found.");
            visit.ExitTime = DateTimeOffset.Now;
        });
    }

    public async Task<IReadOnlyList<ActivityRow>> GetActiveVisitsAsync()
    {
        return await ReadAsync(data => ToRows(data,
            data.Visits.Where(visit => visit.ExitTime is null)
                .OrderBy(visit => visit.EntryTime)));
    }

    public async Task<IReadOnlyList<ActivityRow>> GetHistoryAsync(string? search)
    {
        return await ReadAsync(data =>
        {
            var normalizedSearch = search?.Trim();
            var visits = data.Visits
                .Where(visit =>
                {
                    if (string.IsNullOrEmpty(normalizedSearch))
                    {
                        return true;
                    }

                    var vehicle = data.Vehicles.First(item => item.Id == visit.VehicleId);
                    return vehicle.PlateNumber.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)
                        || vehicle.OwnerName.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase);
                })
                .OrderByDescending(visit => visit.EntryTime)
                .Take(200);
            return ToRows(data, visits);
        });
    }

    public async Task<ReportViewModel> GetReportAsync(string period, DateOnly requestedDate, int requestedYear, int requestedMonth)
    {
        period = period == "monthly" ? "monthly" : "daily";
        var date = requestedDate == default ? DateOnly.FromDateTime(DateTime.Today) : requestedDate;
        var year = requestedYear is >= 2000 and <= 2100 ? requestedYear : DateTime.Today.Year;
        var month = requestedMonth is >= 1 and <= 12 ? requestedMonth : DateTime.Today.Month;
        var start = period == "daily"
            ? date.ToDateTime(TimeOnly.MinValue)
            : new DateTime(year, month, 1);
        var end = period == "daily" ? start.AddDays(1) : start.AddMonths(1);

        return await ReadAsync(data =>
        {
            var visits = data.Visits
                .Where(visit => visit.EntryTime.LocalDateTime >= start && visit.EntryTime.LocalDateTime < end)
                .OrderByDescending(visit => visit.EntryTime)
                .ToList();
            var rows = ToRows(data, visits);
            return new ReportViewModel
            {
                Period = period,
                Date = date,
                Year = year,
                Month = month,
                PeriodLabel = period == "daily" ? date.ToString("MMMM d, yyyy") : new DateTime(year, month, 1).ToString("MMMM yyyy"),
                Entries = visits.Count,
                Exits = visits.Count(visit => visit.ExitTime is not null),
                UniqueVehicles = visits.Select(visit => visit.VehicleId).Distinct().Count(),
                Visits = rows
            };
        });
    }

    public async Task<IReadOnlyList<UserRow>> GetUsersAsync()
    {
        return await ReadAsync(data => data.Users.OrderBy(user => user.Username)
            .Select(user => new UserRow(user.Username, user.DisplayName, user.Role))
            .ToList());
    }

    public async Task CreateUserAsync(UserInput input)
    {
        await UpdateAsync(data =>
        {
            var username = input.Username.Trim();
            var displayName = input.DisplayName.Trim();
            if (username.Length < 3 || displayName.Length == 0)
            {
                throw new InvalidOperationException("Enter a valid username and display name.");
            }

            if (data.Users.Any(user => string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("An account with that username already exists.");
            }

            if (input.Role is not ("Admin" or "Security"))
            {
                throw new InvalidOperationException("Choose a valid account role.");
            }

            data.Users.Add(CreateAccount(username, displayName, input.Role, input.Password));
        });
    }

    public async Task AddSlotAsync(SlotInput input)
    {
        await UpdateAsync(data =>
        {
            var code = input.Code.Trim().ToUpperInvariant();
            if (data.Slots.Any(slot => string.Equals(slot.Code, code, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("A slot with that code already exists.");
            }

            data.Slots.Add(new ParkingSlotRecord { Id = Guid.NewGuid(), Code = code, IsActive = true });
        });
    }

    public async Task SetSlotActiveAsync(Guid id, bool isActive)
    {
        await UpdateAsync(data =>
        {
            var slot = data.Slots.FirstOrDefault(item => item.Id == id)
                ?? throw new InvalidOperationException("The parking slot could not be found.");
            if (!isActive && data.Visits.Any(visit => visit.SlotId == id && visit.ExitTime is null))
            {
                throw new InvalidOperationException("A slot in use cannot be deactivated.");
            }

            slot.IsActive = isActive;
        });
    }

    private OperatorAccount CreateAccount(string username, string displayName, string role, string password)
    {
        var account = new OperatorAccount
        {
            Id = Guid.NewGuid(),
            Username = username,
            DisplayName = displayName,
            Role = role
        };
        account.PasswordHash = _passwordHasher.HashPassword(account, password);
        return account;
    }

    private static string NormalizePlate(string plate) =>
        string.Join(' ', plate.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static IReadOnlyList<ActivityRow> ToRows(ParkingData data, IEnumerable<ParkingVisit> visits) =>
        visits.Select(visit =>
        {
            var vehicle = data.Vehicles.First(item => item.Id == visit.VehicleId);
            var slot = data.Slots.First(item => item.Id == visit.SlotId);
            return new ActivityRow(visit.Id, vehicle.PlateNumber, vehicle.OwnerName, slot.Code, visit.EntryTime, visit.ExitTime);
        }).ToList();

    private async Task<T> ReadAsync<T>(Func<ParkingData, T> action)
    {
        await Gate.WaitAsync();
        try
        {
            return action(await LoadAsync());
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task UpdateAsync(Action<ParkingData> action)
    {
        await Gate.WaitAsync();
        try
        {
            var data = await LoadAsync();
            action(data);
            await SaveAsync(data);
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<ParkingData> LoadAsync()
    {
        if (!File.Exists(_filePath))
        {
            throw new InvalidOperationException("Parking data has not been initialized.");
        }

        await using var stream = File.OpenRead(_filePath);
        return await JsonSerializer.DeserializeAsync<ParkingData>(stream)
            ?? throw new InvalidDataException("The parking data file is empty or invalid.");
    }

    private async Task SaveAsync(ParkingData data)
    {
        var directory = Path.GetDirectoryName(_filePath)
            ?? throw new InvalidOperationException("The parking data directory is not configured.");
        Directory.CreateDirectory(directory);
        var temporaryPath = _filePath + ".tmp";
        await using (var stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, data, JsonOptions);
        }

        File.Move(temporaryPath, _filePath, true);
    }
}
