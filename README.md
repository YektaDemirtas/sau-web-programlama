# Veteriner Takip Sistemi (VTS)

- **Öğrenci Numarası / Adı Soyadı:** B251210387 — Hasan Yekta Demirtaş
- **Ders:** Sakarya Üniversitesi Bilgisayar Mühendisliği — Web Programlama (2026-2027 Güz)
- **Ders Grubu:** 1/A
- **GitHub Deposu:** https://github.com/YektaDemirtas/sau-web-programlama

---

## Proje Hakkında

**Veteriner Takip Sistemi (VTS)**, ASP.NET Core MVC (**.NET 10 LTS**) ve **PostgreSQL** kullanılarak geliştirilmiş bir **Veteriner Kliniği Randevu ve Hasta Takip Sistemi**dir.

Sistem kapsamında:
- **Klinik ve Hizmet Yönetimi:** Veteriner kliniklerinin çalışma saatleri, iletişim bilgileri ve sunduğu hizmetler (muayene, aşı, kısırlaştırma, diş temizliği, tıraş/bakım vb.) süre ve ücretleriyle yönetilir.
- **Veteriner Hekim Yönetimi:** Hekimlerin uzmanlık alanları, verebildiği hizmetler (N–N eşleştirme) ve haftalık müsaitlik aralıkları tanımlanır.
- **Hayvan Sahibi, Evcil Hayvan ve Aşı Takibi:** Hayvan sahipleri sisteme üye olup birden fazla evcil hayvan (tür, ırk, doğum tarihi, kilo, opsiyonel fotoğraf) kaydedebilir; geçmiş ve yaklaşan aşı takvimleri ile tamamlanan randevulara ait muayene notlarını takip edebilir.
- **Çakışma Kontrollü Randevu Sistemi:** Hayvan sahipleri hizmet ve tarih seçtiğinde o gün müsait olan hekim ve boş saatleri görür. Randevular `Bekliyor` durumunda oluşturulur; hizmet süresi dâhil hekim/hayvan çakışması ve müsaitlik penceresi sunucu tarafında doğrulanır. `Admin` veya ilgili `Veteriner` randevuyu onaylar/reddeder ve tamamlandığında muayene notu girer.
- **Rol ve Sahiplik Yetkilendirmesi:** `Admin`, `Veteriner` ve `Uye` olmak üzere 3 rol bulunur. Bir üye adres çubuğunda ID değiştirerek başka bir üyenin evcil hayvanını, aşı kaydını veya randevusunu görüntüleyemez/değiştiremez (`Forbid` / `403`).
- **REST API ve LINQ Raporlama:** Entity yerine yalnızca DTO döndüren, LINQ filtreleme ve `GroupBy` ciro raporlaması içeren REST API uçları sunulur.
- **MCP (Model Context Protocol) Sunucusu:** `ModelContextProtocol.AspNetCore` ile `/mcp` adresinde yetkilendirmeli bir MCP sunucusu barındırılır. MVC sayfaları, REST API ve MCP araçları aynı servis katmanını (`IAppointmentService`, `IVaccinationService`) kullanır.

---

## Kullanılan Teknolojiler

| Katman / Alan | Teknoloji |
|---|---|
| Framework | ASP.NET Core MVC (.NET 10 LTS) |
| Dil | C# |
| Veritabanı | PostgreSQL 17 |
| ORM | Entity Framework Core 10 (Code First, Migration) + `Npgsql` + LINQ |
| Kimlik Doğrulama & Yetkilendirme | ASP.NET Core Identity (`Admin`, `Veteriner`, `Uye`) + Kişisel MCP Bearer Token |
| Yapay Zekâ Entegrasyonu | `ModelContextProtocol.AspNetCore` (v2.4.1 — Streamable HTTP) |
| Ön Yüz (Front-End) | Bootstrap 5, HTML5, CSS3, JavaScript, jQuery + Unobtrusive Validation |

---

## Roller ve Varsayılan Test Hesapları (Seed Data)

Uygulama ilk kez çalıştırıldığında `DbSeeder` tarafından 3 rol, örnek klinik/hizmet/hekim/müsaitlik/evcil hayvan/aşı/randevu kayıtları ve aşağıdaki test hesapları otomatik oluşturulur:

| Rol | E-posta | Şifre | Yetki Özeti |
|---|---|---|---|
| **Admin** | `b251210387@sakarya.edu.tr` | `sau` | Tüm klinik, hizmet, veteriner, hayvan, aşı, randevu ve ciro raporları yönetimi |
| **Veteriner** | `vet.ayse@vts.local` / `vet.mehmet@vts.local` | `Vet123!` | Kendi müsaitlik saatleri, kendisine ait randevuları onay/red ve muayene notu girişi, hasta/aşı takibi |
| **Üye (Hayvan Sahibi)** | `uye@vts.local` | `Uye123!` | Yalnızca kendi evcil hayvanları (`Pamuk`), aşı kayıtları ve randevuları |

---

## Veritabanı Modeli (ER Diyagramı)

Uygulama, **Entity Framework Core (Code First)** ve **PostgreSQL** ile aşağıdaki ilişkisel veri modelini kullanır:

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : "sahiptir"
    ApplicationUser ||--o| Veterinarian : "hesap_eslesmesi"
    Clinic ||--o{ VetService : "sunar"
    Clinic ||--o{ Veterinarian : "calistirir"
    Veterinarian ||--o{ VeterinarianService : "verebilir"
    VetService ||--o{ VeterinarianService : "atanir"
    Veterinarian ||--o{ VeterinarianAvailability : "musaitlik"
    Pet ||--o{ VaccinationRecord : "asi_gecmisi"
    Veterinarian ||--o{ VaccinationRecord : "uygular"
    Pet ||--o{ Appointment : "randevu_alir"
    Veterinarian ||--o{ Appointment : "bakar"
    VetService ||--o{ Appointment : "hizmet_turu"

    Clinic {
        int Id PK
        string Name
        string Address
        string Phone
        time OpeningTime
        time ClosingTime
        string WorkingDays
    }
    VetService {
        int Id PK
        int ClinicId FK
        string Name
        int DurationMinutes
        decimal Price
        bool IsActive
    }
    Veterinarian {
        int Id PK
        int ClinicId FK
        string UserId FK
        string FullName
        string Specialty
        bool IsActive
    }
    VeterinarianAvailability {
        int Id PK
        int VeterinarianId FK
        int DayOfWeek
        time StartTime
        time EndTime
        bool IsActive
    }
    Pet {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        date BirthDate
        decimal WeightKg
        string PhotoUrl
    }
    VaccinationRecord {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        string VaccineName
        date AdministeredDate
        date NextDueDate
    }
    Appointment {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        int VetServiceId FK
        date AppointmentDate
        time StartTime
        time EndTime
        int DurationMinutes
        decimal Price
        int Status
        string ExaminationNotes
    }
```

---

## Uygulama Ekran Görüntüleri

### Ana Sayfa
![VTS Ana Sayfa](docs/screenshots/01-home.png)

### Admin Paneli
![VTS Admin Paneli](docs/screenshots/02-admin-dashboard.png)

### Evcil Hayvan Detay, Aşı Geçmişi ve Randevu Özeti (`Pamuk`)
![Evcil Hayvan Detay Sayfası](docs/screenshots/03-pets-details.png)

### Çakışma Kontrollü Randevu Alma (Canlı Boş Saat Seçicisi)
![Randevu Alma ve Boş Saatler](docs/screenshots/04-appointment-create.png)

### Admin Raporlar ve REST API Ciro Raporu
![Admin Raporlar ve REST API](docs/screenshots/05-admin-reports-api.png)

---

## REST API Uçları

Tüm REST API uçları EF Core entity'leri yerine DTO döndürür, LINQ ile filtreleme/gruplama yapar ve uygun HTTP durum kodlarını (`200`, `201`, `400`, `401`, `403`, `404`) kullanır.

| Metot | Uç | Yetki | Açıklama |
|---|---|---|---|
| `GET` | `/api/veterinarians?clinicId=&serviceId=&specialty=` | Herkese açık | LINQ filtrelemeyle veteriner hekimleri, hizmetlerini ve müsaitliklerini listeler |
| `GET` | `/api/veterinarians/{id}` | Herkese açık | Belirli bir veteriner hekimin detay DTO'sunu döner |
| `GET` | `/api/veterinarians/available?serviceId=&date=` | Herkese açık | Belirli bir tarihte seçilen hizmet için uygun hekim ve boş saatleri döner |
| `GET` | `/api/pets/{id}/vaccinations` | Giriş gerekli (`Üye` kendi hayvanı, `Veteriner`/`Admin` tümü) | Evcil hayvanın aşı geçmişi, yaklaşan ve gecikmiş aşılarını döner |
| `GET` | `/api/appointments?status=&date=` | Giriş gerekli | Kullanıcının rolüne göre yetkili olduğu randevuları listeler |
| `POST` | `/api/appointments` | `Üye` / `Admin` | Çakışma ve müsaitlik kontrolü ile `Bekliyor` durumunda randevu oluşturur (`201 Created`) |
| `GET` | `/api/reports/service-revenue?from=&to=&clinicId=` | `Admin` | LINQ `GroupBy` ile hizmet türüne göre randevu sayısı ve ciro raporunu döner |

### Örnek REST API İsteği ve Cevabı

**İstek:**
```http
GET /api/veterinarians/available?serviceId=1&date=2026-12-18
Accept: application/json
```

**Cevap (`200 OK`):**
```json
{
  "serviceId": 1,
  "serviceName": "Genel Muayene",
  "durationMinutes": 30,
  "price": 600.00,
  "date": "2026-12-18",
  "message": null,
  "veterinarians": [
    {
      "veterinarianId": 1,
      "veterinarianName": "Dr. Ayşe Yılmaz",
      "specialty": "Küçük Hayvan, Cerrahi",
      "clinicName": "Sakarya Pati Veteriner Kliniği",
      "availableTimes": ["09:00", "09:30", "10:00", "10:30", "11:00"]
    }
  ]
}
```

---

## Yapay Zekâ Entegrasyonu — MCP (Model Context Protocol) Sunucusu

Uygulama, resmî `ModelContextProtocol.AspNetCore` paketi kullanılarak `/mcp` adresinde Streamable HTTP tabanlı bir MCP sunucusu barındırır.

- **Ortak Servis Katmanı:** Tüm MCP araçları, MVC sayfaları ve REST API ile aynı `IAppointmentService` ve `IVaccinationService` iş kurallarını kullanır.
- **Yetkilendirme ve Veri İzolasyonu:** `/mcp` ucu `McpPolicy` ile korunur. Kullanıcılar giriş yaptıktan sonra **MCP** (`/Account/McpToken`) sayfasından kendilerine özel bir `Bearer` erişim anahtarı oluşturabilir (veritabanında yalnızca SHA-256 özeti saklanır). Yetkisiz istekler `401 Unauthorized` döner ve her araç yalnızca oturum sahibinin yetkili olduğu verileri döndürür.

### Sunulan MCP Araçları

| Araç Adı | İşlem Türü | Parametreler | Açıklama |
|---|---|---|---|
| `hizmetler_ve_hayvanlar` | Okuma | — | Oturum sahibinin evcil hayvanlarını ve aktif hizmetleri ID bilgileriyle listeler |
| `uygun_saatler` | Okuma | `hizmetId`, `tarih` (`YYYY-AA-GG`) | Seçilen hizmet ve gün için boş hekimleri ve uygun saatleri döner |
| `asi_takvimi` | Okuma | `hayvanAdi` | Kullanıcının ilgili evcil hayvanının geçmiş, yaklaşan ve gecikmiş aşılarını döner |
| `randevu_olustur` | Yazma | `hayvanId`, `hizmetId`, `veterinerId`, `tarih`, `saat`, `notlar?` | `Bekliyor` durumunda randevu oluşturur; çakışma veya müsaitlik sorunu varsa nedenini açıklar |

### MCP Inspector Canlı Test Ekran Görüntüsü (`asi_takvimi("Pamuk")`)

![MCP Inspector VTS-McpServer Testi](docs/screenshots/06-mcp-inspector.png)

### MCP Inspector ile Çalıştırma Adımları

1. Uygulamayı başlatın (`dotnet run`) ve tarayıcıdan bir kullanıcı hesabıyla giriş yapıp `/Account/McpToken` sayfasından kişisel erişim anahtarı oluşturun.
2. Yeni bir terminalde MCP Inspector'ı doğrudan VTS sunucusuna bağlı olarak başlatın:
   ```bash
   npx @modelcontextprotocol/inspector --transport http --server-url http://localhost:5096/mcp --header "Authorization: Bearer <OLUSTURULAN_ANAHTAR>"
   ```
3. Açılan arayüzde **Tools** sekmesinden `hizmetler_ve_hayvanlar`, `asi_takvimi`, `uygun_saatler` ve `randevu_olustur` araçlarını seçip **Execute Tool** ile çalıştırabilirsiniz.

---

## Geliştirme Ortamı Kurulumu

### Gereksinimler
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [PostgreSQL 17+](https://www.postgresql.org/)
- `dotnet-ef` aracı (`dotnet tool install --global dotnet-ef --version 10.*`)

### Yerel Çalıştırma

1. Depoyu klonlayın:
   ```bash
   git clone https://github.com/YektaDemirtas/sau-web-programlama.git
   cd sau-web-programlama
   ```

2. PostgreSQL üzerinde `vts_db` veritabanını oluşturun:
   ```bash
   createdb vts_db
   ```

3. Bağlantı dizesini repoya yazmadan **User Secrets** ile tanımlayın:
   ```bash
   cd VTS
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=vts_db;Username=<KULLANICI>;Password=<PAROLA>"
   ```

4. Veritabanı tablolarını oluşturun:
   ```bash
   dotnet ef database update
   ```

5. Uygulamayı derleyin ve çalıştırın:
   ```bash
   dotnet build
   dotnet run
   ```
