namespace VTS.DTOs;

public class VaccinationRecordDto
{
    public int Id { get; set; }
    public string VaccineName { get; set; } = string.Empty;
    public string AdministeredDate { get; set; } = string.Empty;
    public string? NextDueDate { get; set; }
    public string? VeterinarianName { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class PetVaccinationReportDto
{
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public List<VaccinationRecordDto> AllVaccinations { get; set; } = new();
    public List<VaccinationRecordDto> UpcomingVaccinations { get; set; } = new();
    public List<VaccinationRecordDto> OverdueVaccinations { get; set; } = new();
}
