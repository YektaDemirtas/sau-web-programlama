using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VTS.Constants;
using VTS.Data;
using VTS.Helpers;
using VTS.Services;

namespace VTS.Mcp;

[McpServerToolType]
public class VtsMcpTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IAppointmentService _appointmentService;
    private readonly IVaccinationService _vaccinationService;
    private readonly ApplicationDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public VtsMcpTools(
        IAppointmentService appointmentService,
        IVaccinationService vaccinationService,
        ApplicationDbContext context,
        IHttpContextAccessor httpContextAccessor)
    {
        _appointmentService = appointmentService;
        _vaccinationService = vaccinationService;
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    [McpServerTool(Name = "hizmetler_ve_hayvanlar", ReadOnly = true)]
    [Description("Oturum açmış kullanıcının kendi evcil hayvanlarını ve klinikte sunulan aktif hizmetleri ID bilgileriyle listeler.")]
    public async Task<string> ListServicesAndPetsAsync()
    {
        var (userId, isAdmin, isVet) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            return ToJson(new { hata = "Yetkilendirme bilgisi bulunamadı." });
        }

        var petsQuery = _context.Pets.AsQueryable();
        if (!isAdmin && !isVet)
        {
            petsQuery = petsQuery.Where(p => p.OwnerId == userId);
        }

        var pets = await petsQuery
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                hayvanId = p.Id,
                ad = p.Name,
                tur = p.Species,
                irk = p.Breed,
                kiloKg = p.WeightKg
            })
            .ToListAsync();

        var services = await _context.VetServices
            .Include(s => s.Clinic)
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new
            {
                hizmetId = s.Id,
                ad = s.Name,
                klinik = s.Clinic != null ? s.Clinic.Name : string.Empty,
                sureDakika = s.DurationMinutes,
                ucretTl = s.Price
            })
            .ToListAsync();

        return ToJson(new
        {
            evcilHayvanlar = pets,
            aktifHizmetler = services
        });
    }

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Seçilen hizmet ve tarih (YYYY-AA-GG) için o gün boş olan veteriner hekimleri ve uygun randevu saatlerini listeler.")]
    public async Task<string> GetAvailableSlotsAsync(
        [Description("Hizmet ID değeri (ör. 1: Genel Muayene, 2: Karma Aşı)")] int hizmetId,
        [Description("Sorgulanacak tarih, YYYY-AA-GG formatında (ör. 2026-12-16)")] string tarih)
    {
        var (userId, _, _) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            return ToJson(new { hata = "Yetkilendirme bilgisi bulunamadı." });
        }

        if (!DateOnly.TryParseExact(tarih.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return ToJson(new { basarili = false, mesaj = "Tarih formatı geçersiz. YYYY-AA-GG (ör. 2026-12-16) şeklinde giriniz." });
        }

        var availability = await _appointmentService.GetAvailableSlotsAsync(hizmetId, parsedDate);
        if (!availability.Found)
        {
            return ToJson(new { basarili = false, mesaj = availability.Message ?? "Hizmet bulunamadı." });
        }

        return ToJson(new
        {
            basarili = true,
            hizmetId = availability.ServiceId,
            hizmetAdi = availability.ServiceName,
            sureDakika = availability.DurationMinutes,
            ucretTl = availability.Price,
            tarih = availability.Date.ToString("yyyy-MM-dd"),
            mesaj = availability.Message,
            uygunHekimler = availability.Veterinarians.Select(v => new
            {
                veterinerId = v.VeterinarianId,
                hekimAdi = v.VeterinarianName,
                uzmanlik = v.Specialty,
                klinik = v.ClinicName,
                bosSaatler = v.AvailableTimes.Select(t => t.ToString("HH:mm")).ToList()
            })
        });
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Oturum açmış kullanıcıya ait evcil hayvanın geçmiş, yaklaşan ve gecikmiş aşı kayıtlarını döner.")]
    public async Task<string> GetVaccinationScheduleAsync(
        [Description("Evcil hayvanın adı (ör. Pamuk)")] string hayvanAdi)
    {
        var (userId, isAdmin, isVet) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            return ToJson(new { hata = "Yetkilendirme bilgisi bulunamadı." });
        }

        if (string.IsNullOrWhiteSpace(hayvanAdi))
        {
            return ToJson(new { basarili = false, mesaj = "Lütfen bir evcil hayvan adı belirtiniz." });
        }

        var summaries = await _vaccinationService.GetPetVaccinationSummariesByNameAsync(
            hayvanAdi,
            userId,
            isAdmin || isVet);

        if (!summaries.Any())
        {
            return ToJson(new
            {
                basarili = false,
                mesaj = $"Hesabınıza kayıtlı \"{hayvanAdi}\" adında bir evcil hayvan bulunamadı."
            });
        }

        return ToJson(new
        {
            basarili = true,
            hayvanlar = summaries.Select(s => new
            {
                hayvanId = s.PetId,
                ad = s.PetName,
                tur = s.Species,
                irk = s.Breed,
                yaklasanAsilar = s.UpcomingVaccinations.Select(MapVaccine),
                gecikmisAsilar = s.OverdueVaccinations.Select(MapVaccine),
                tumAsilar = s.AllVaccinations.Select(MapVaccine)
            })
        });
    }

    [McpServerTool(Name = "randevu_olustur", Destructive = false)]
    [Description("Oturum açmış kullanıcının evcil hayvanı için 'Bekliyor' durumunda yeni randevu oluşturur; saat uygun değilse veya çakışma varsa nedenini açıklar.")]
    public async Task<string> CreateAppointmentAsync(
        [Description("Randevu alınacak evcil hayvanın ID değeri")] int hayvanId,
        [Description("Alınacak hizmetin ID değeri")] int hizmetId,
        [Description("Seçilen veteriner hekimin ID değeri")] int veterinerId,
        [Description("Randevu tarihi, YYYY-AA-GG formatında (ör. 2026-12-16)")] string tarih,
        [Description("Başlangıç saati, SS:DD formatında (ör. 10:30)")] string saat,
        [Description("Opsiyonel şikayet veya not")] string? notlar = null)
    {
        var (userId, isAdmin, _) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            return ToJson(new { basarili = false, mesaj = "Yetkilendirme bilgisi bulunamadı." });
        }

        if (!DateOnly.TryParseExact(tarih.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return ToJson(new { basarili = false, mesaj = "Tarih formatı geçersiz. YYYY-AA-GG (ör. 2026-12-16) şeklinde giriniz." });
        }

        if (!TimeOnly.TryParseExact(saat.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedTime))
        {
            return ToJson(new { basarili = false, mesaj = "Saat formatı geçersiz. SS:DD (ör. 10:30) şeklinde giriniz." });
        }

        var result = await _appointmentService.CreateAppointmentAsync(
            new CreateAppointmentRequest
            {
                PetId = hayvanId,
                VetServiceId = hizmetId,
                VeterinarianId = veterinerId,
                AppointmentDate = parsedDate,
                StartTime = parsedTime,
                OwnerNotes = notlar
            },
            userId,
            isAdmin);

        if (!result.Succeeded || result.Appointment is null)
        {
            return ToJson(new
            {
                basarili = false,
                yetkiHatasi = result.IsForbidden,
                mesaj = result.ErrorMessage ?? "Randevu oluşturulamadı."
            });
        }

        var appt = result.Appointment;
        return ToJson(new
        {
            basarili = true,
            mesaj = "Randevu 'Bekliyor' durumunda oluşturuldu.",
            randevu = new
            {
                randevuId = appt.Id,
                hayvan = appt.Pet?.Name,
                hizmet = appt.VetService?.Name,
                hekim = appt.Veterinarian?.FullName,
                tarih = appt.AppointmentDate.ToString("yyyy-MM-dd"),
                saatAraligi = $"{appt.StartTime:HH:mm} - {appt.EndTime:HH:mm}",
                sureDakika = appt.DurationMinutes,
                ucretTl = appt.Price,
                durum = AppointmentStatusHelper.ToTurkishName(appt.Status)
            }
        });
    }

    private (string? UserId, bool IsAdmin, bool IsVet) GetCurrentUserContext()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return (null, false, false);
        }

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = user.IsInRole(AppRoles.Admin);
        var isVet = user.IsInRole(AppRoles.Veterinarian);
        return (userId, isAdmin, isVet);
    }

    private static object MapVaccine(VaccinationScheduleItem v) => new
    {
        asiAdi = v.VaccineName,
        yapildigiTarih = v.AdministeredDate.ToString("yyyy-MM-dd"),
        sonrakiDozTarihi = v.NextDueDate?.ToString("yyyy-MM-dd"),
        hekim = v.VeterinarianName,
        durum = v.Status,
        notlar = v.Notes
    };

    private static string ToJson(object payload) => JsonSerializer.Serialize(payload, JsonOptions);
}
