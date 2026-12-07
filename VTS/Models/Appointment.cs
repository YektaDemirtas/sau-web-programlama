using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace VTS.Models;

public class Appointment
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    public Pet? Pet { get; set; }

    [Required]
    [Display(Name = "Veteriner Hekim")]
    public int VeterinarianId { get; set; }

    public Veterinarian? Veterinarian { get; set; }

    [Required]
    [Display(Name = "Hizmet")]
    public int VetServiceId { get; set; }

    public VetService? VetService { get; set; }

    [Required(ErrorMessage = "Randevu tarihi zorunludur.")]
    [Display(Name = "Randevu Tarihi")]
    public DateOnly AppointmentDate { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç Saati")]
    public TimeOnly StartTime { get; set; }

    [Required]
    [Display(Name = "Bitiş Saati")]
    public TimeOnly EndTime { get; set; }

    [Range(10, 480)]
    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; }

    [Range(0, 100000)]
    [Precision(10, 2)]
    [Display(Name = "Ücret (TL)")]
    public decimal Price { get; set; }

    [Display(Name = "Durum")]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    [StringLength(500)]
    [Display(Name = "Hayvan Sahibi Notu")]
    public string? OwnerNotes { get; set; }

    [StringLength(2000)]
    [Display(Name = "Muayene Notu")]
    public string? ExaminationNotes { get; set; }

    [StringLength(500)]
    [Display(Name = "Red Nedeni")]
    public string? RejectionReason { get; set; }

    [Display(Name = "Oluşturulma Tarihi")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
