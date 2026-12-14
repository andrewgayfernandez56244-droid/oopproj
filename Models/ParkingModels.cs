namespace DwccParkSys.Models;

public sealed class OperatorAccount
{
    public Guid Id { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}

public sealed class VehicleRecord
{
    public Guid Id { get; set; }
    public string PlateNumber { get; set; } = "";
    public string VehicleType { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string OwnerType { get; set; } = "";
    public DateTimeOffset RegisteredAt { get; set; }
}

public sealed class ParkingSlotRecord
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class ParkingVisit
{
    public Guid Id { get; set; }
    public Guid VehicleId { get; set; }
    public Guid SlotId { get; set; }
    public DateTimeOffset EntryTime { get; set; }
    public DateTimeOffset? ExitTime { get; set; }
}

public sealed class ParkingData
{
    public int SampleDataVersion { get; set; }
    public List<OperatorAccount> Users { get; set; } = [];
    public List<VehicleRecord> Vehicles { get; set; } = [];
    public List<ParkingSlotRecord> Slots { get; set; } = [];
    public List<ParkingVisit> Visits { get; set; } = [];
}

public sealed record ActivityRow(
    Guid VisitId,
    string PlateNumber,
    string OwnerName,
    string SlotCode,
    DateTimeOffset EntryTime,
    DateTimeOffset? ExitTime);

public sealed record VehicleRow(VehicleRecord Vehicle, bool IsParked, string? SlotCode);
public sealed record SlotRow(ParkingSlotRecord Slot, string? PlateNumber);
public sealed record UserRow(string Username, string DisplayName, string Role);

public sealed class DashboardViewModel
{
    public int TotalSlots { get; init; }
    public int AvailableSlots { get; init; }
    public int OccupiedSlots { get; init; }
    public int RegisteredVehicles { get; init; }
    public IReadOnlyList<ActivityRow> RecentActivity { get; init; } = [];
}

public sealed class VehicleInput
{
    public Guid? Id { get; set; }

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(12, MinimumLength = 2)]
    [System.ComponentModel.DataAnnotations.RegularExpression(@"^[A-Za-z0-9 -]+$",
        ErrorMessage = "Use letters, numbers, spaces, or hyphens only.")]
    public string PlateNumber { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(40)]
    public string VehicleType { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(100)]
    public string OwnerName { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string OwnerType { get; set; } = "";
}

public sealed class EntryInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public Guid? VehicleId { get; set; }

    [System.ComponentModel.DataAnnotations.Required]
    public Guid? SlotId { get; set; }
}

public sealed class SlotInput
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(12)]
    [System.ComponentModel.DataAnnotations.RegularExpression(@"^[A-Za-z0-9-]+$",
        ErrorMessage = "Use letters, numbers, or hyphens only.")]
    public string Code { get; set; } = "";
}

public sealed class UserInput
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(40, MinimumLength = 3)]
    public string Username { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(80)]
    public string DisplayName { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string Role { get; set; } = "Security";

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MinLength(12,
        ErrorMessage = "Use a temporary password of at least 12 characters.")]
    public string Password { get; set; } = "";
}

public sealed class ReportViewModel
{
    public string Period { get; init; } = "daily";
    public DateOnly Date { get; init; }
    public int Year { get; init; }
    public int Month { get; init; }
    public string PeriodLabel { get; init; } = "";
    public int Entries { get; init; }
    public int Exits { get; init; }
    public int UniqueVehicles { get; init; }
    public IReadOnlyList<ActivityRow> Visits { get; init; } = [];
}
