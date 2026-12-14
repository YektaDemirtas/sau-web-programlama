using System.ComponentModel.DataAnnotations;

namespace VTS.DTOs;

public class CreateAppointmentApiRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir evcil hayvan ID giriniz.")]
    public int PetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir hizmet ID giriniz.")]
    public int VetServiceId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir veteriner hekim ID giriniz.")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Randevu tarihi zorunludur.")]
    public DateOnly AppointmentDate { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    public TimeOnly StartTime { get; set; }

    [StringLength(500)]
    public string? OwnerNotes { get; set; }
}

public class AppointmentResponseDto
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public int VetServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;
    public string AppointmentDate { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? OwnerNotes { get; set; }
    public string? ExaminationNotes { get; set; }
}
