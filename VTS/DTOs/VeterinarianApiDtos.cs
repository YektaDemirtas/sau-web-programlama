namespace VTS.DTOs;

public class AvailabilitySlotDto
{
    public string Day { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
}

public class VeterinarianSummaryDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public int ClinicId { get; set; }
    public string ClinicName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<string> Services { get; set; } = new();
    public List<AvailabilitySlotDto> WeeklyAvailabilities { get; set; } = new();
}

public class AvailableVeterinarianSlotsDto
{
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;
    public List<string> AvailableTimes { get; set; } = new();
}

public class ServiceAvailabilityResponseDto
{
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string Date { get; set; } = string.Empty;
    public string? Message { get; set; }
    public List<AvailableVeterinarianSlotsDto> Veterinarians { get; set; } = new();
}
