using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using IskurOtomasyonu.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Supabase;

namespace IskurOtomasyonu.Services
{
    public interface ISupabaseService
    {
        bool IsConfigured { get; }
        string CurrentUrl { get; }
        Task<bool> TestConnectionAsync(string? url = null, string? key = null);
        Task UpdateCredentialsAsync(string url, string key);
        Task<string> UploadFileAsync(IFormFile file, string subFolder);
        Task<ApplicationEntity> SaveApplicationAsync(ApplicationEntity application, List<ApplicationDocumentEntity> documents);
        Task<ApplicationEntity?> GetApplicationByTrackingAsync(string tcNo, string trackingCode);
        Task<List<ApplicationDocumentEntity>> GetApplicationDocumentsAsync(Guid applicationId);
        Task<List<ApplicationEntity>> GetAllApplicationsAsync(string? statusFilter = null, string? typeFilter = null, string? searchTerm = null);
        Task<ApplicationEntity?> GetApplicationByIdAsync(Guid id);
        Task<bool> UpdateApplicationStatusAsync(Guid id, string newStatus, string? adminNotes);
        Task<bool> AddAdditionalDocumentAsync(Guid applicationId, ApplicationDocumentEntity doc);

        // Stage 2: Birim Yönetimi ve Görevlendirme
        Task<List<UnitEntity>> GetAllUnitsAsync(string? facultyScope = null);
        Task<UnitEntity?> GetUnitByIdAsync(Guid id);
        Task<bool> SaveUnitAsync(UnitEntity unit);
        Task<bool> DeleteUnitAsync(Guid id);
        Task<bool> AssignStudentToUnitAsync(Guid applicationId, Guid unitId, string? notes, DateTime? startDate);
        Task<bool> RemoveStudentAssignmentAsync(Guid applicationId);
        Task<int> AutoAssignApprovedStudentsAsync(string? facultyScope = null);

        // Stage 3: Öğrenci Giriş ve Kimlik Yönetimi
        Task<StudentEntity?> AuthenticateStudentAsync(string email, string password);
        Task<StudentEntity?> GetStudentByEmailAsync(string email);
        Task<bool> RegisterStudentAsync(StudentEntity student);
        Task<List<StudentEntity>> GetAllStudentsAsync();
    }

    public class SupabaseService : ISupabaseService
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<SupabaseService> _logger;
        private Supabase.Client? _supabaseClient;
        private string _url = string.Empty;
        private string _key = string.Empty;
        private readonly string _localStoragePath;
        private readonly string _localDbPath;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_url) && 
                                    !string.IsNullOrWhiteSpace(_key) && 
                                    _url != "YOUR_SUPABASE_PROJECT_URL" &&
                                    _key != "YOUR_SUPABASE_ANON_KEY" && IsServerKey(_key);

        public static bool IsServerKey(string key)
        {
            if(key.StartsWith("sb_secret_",StringComparison.Ordinal))return true;
            try {var parts=key.Split('.');if(parts.Length!=3)return false;var payload=parts[1].Replace('-','+').Replace('_','/');payload=payload.PadRight((payload.Length+3)/4*4,'=');using var doc=JsonDocument.Parse(Convert.FromBase64String(payload));return doc.RootElement.TryGetProperty("role",out var role)&&role.GetString()=="service_role";}
            catch(FormatException){return false;}catch(JsonException){return false;}
        }

        public string CurrentUrl => _url;

        public SupabaseService(IConfiguration configuration, IWebHostEnvironment env, ILogger<SupabaseService> logger)
        {
            _configuration = configuration;
            _env = env;
            _logger = logger;

            _localStoragePath = Path.Combine(_env.ContentRootPath, "App_Data", "uploads");
            _localDbPath = Path.Combine(_env.ContentRootPath, "App_Data");

            if (!Directory.Exists(_localStoragePath))
                Directory.CreateDirectory(_localStoragePath);
            if (!Directory.Exists(_localDbPath))
                Directory.CreateDirectory(_localDbPath);

            LoadCredentials();
            InitializeSupabaseClient();
        }

        private void LoadCredentials()
        {
            var configUrl = _configuration["Supabase:Url"];
            var configKey = _configuration["Supabase:ServerKey"] ?? _configuration["Supabase:Key"];

            // Check if there is a saved settings file in App_Data
            var savedSettingsFile = Path.Combine(_localDbPath, "supabase_config.json");
            if (File.Exists(savedSettingsFile))
            {
                try
                {
                    var json = File.ReadAllText(savedSettingsFile);
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                    if (dict != null && dict.TryGetValue("Url", out var savedUrl) && dict.TryGetValue("Key", out var savedKey))
                    {
                        if (!string.IsNullOrWhiteSpace(savedUrl)) configUrl = savedUrl;
                        if (!string.IsNullOrWhiteSpace(savedKey)) configKey = savedKey;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to read saved supabase_config.json");
                }
            }

            _url = Environment.GetEnvironmentVariable("Supabase__Url") ?? configUrl ?? string.Empty;
            _key = Environment.GetEnvironmentVariable("Supabase__ServerKey") ?? configKey ?? string.Empty;
        }

        private void InitializeSupabaseClient()
        {
            if (IsConfigured)
            {
                try
                {
                    var options = new SupabaseOptions
                    {
                        AutoRefreshToken = true,
                        AutoConnectRealtime = false
                    };
                    _supabaseClient = new Supabase.Client(_url, _key, options);
                    _supabaseClient.InitializeAsync().Wait();
                    _logger.LogInformation("Supabase Client initialized successfully with URL: {Url}", _url);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to initialize Supabase client.");
                    _supabaseClient = null;
                }
            }
        }

        public async Task<bool> TestConnectionAsync(string? url = null, string? key = null)
        {
            var testUrl = url ?? _url;
            var testKey = key ?? _key;

            if (string.IsNullOrWhiteSpace(testUrl) || string.IsNullOrWhiteSpace(testKey) || !IsServerKey(testKey))
                return false;

            try
            {
                var options = new SupabaseOptions { AutoRefreshToken = false };
                var testClient = new Supabase.Client(testUrl, testKey, options);
                await testClient.InitializeAsync();
                var result = await testClient.From<ApplicationEntity>().Limit(1).Get();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Supabase connection test failed.");
                return false;
            }
        }

        public async Task UpdateCredentialsAsync(string url, string key)
        {
            _url = url.Trim();
            _key = key.Trim();

            var savedSettingsFile = Path.Combine(_localDbPath, "supabase_config.json");
            var dict = new Dictionary<string, string> { { "Url", _url }, { "Key", _key } };
            await File.WriteAllTextAsync(savedSettingsFile, JsonSerializer.Serialize(dict, new JsonSerializerOptions { WriteIndented = true }));

            InitializeSupabaseClient();
        }

        public async Task<string> UploadFileAsync(IFormFile file, string subFolder)
        {
            if (file == null || file.Length == 0)
                return string.Empty;

            var ext = Path.GetExtension(file.FileName);
            var safeFileName = $"{Guid.NewGuid():N}{ext}";

            // 1. Try Supabase Storage if configured
            // 2. Local Storage Fallback
            var folder = Path.Combine(_localStoragePath, subFolder);
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            var localFilePath = Path.Combine(folder, safeFileName);
            using (var stream = new FileStream(localFilePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return $"/uploads/{subFolder}/{safeFileName}";
        }

        public async Task<ApplicationEntity> SaveApplicationAsync(ApplicationEntity application, List<ApplicationDocumentEntity> documents)
        {
            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var response = await _supabaseClient.From<ApplicationEntity>().Insert(application);
                    var savedApp = response.Models.FirstOrDefault() ?? application;

                    foreach (var doc in documents)
                    {
                        doc.ApplicationId = savedApp.Id;
                        await _supabaseClient.From<ApplicationDocumentEntity>().Insert(doc);
                    }

                    // Save a local shadow copy too for redundancy
                    SaveLocalShadow(savedApp, documents);

                    return savedApp;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Supabase insert failed, saving to local JSON storage as backup.");
                }
            }

            // Fallback: Local database store
            SaveLocalShadow(application, documents);
            return application;
        }

        public async Task<ApplicationEntity?> GetApplicationByTrackingAsync(string tcNo, string trackingCode)
        {
            if (string.IsNullOrWhiteSpace(tcNo) || string.IsNullOrWhiteSpace(trackingCode))
                return null;

            tcNo = tcNo.Trim();
            trackingCode = trackingCode.Trim().ToUpperInvariant();

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var response = await _supabaseClient
                        .From<ApplicationEntity>()
                        .Filter("tc_no", Supabase.Postgrest.Constants.Operator.Equals, tcNo)
                        .Filter("tracking_code", Supabase.Postgrest.Constants.Operator.Equals, trackingCode)
                        .Single();

                    if (response != null)
                        return response;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase query failed, falling back to local data.");
                }
            }

            // Local fallback
            var localApps = GetLocalApplications();
            return localApps.FirstOrDefault(a => 
                string.Equals(a.TcNo, tcNo, StringComparison.OrdinalIgnoreCase) && 
                string.Equals(a.TrackingCode, trackingCode, StringComparison.OrdinalIgnoreCase));
        }

        public async Task<List<ApplicationDocumentEntity>> GetApplicationDocumentsAsync(Guid applicationId)
        {
            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var response = await _supabaseClient
                        .From<ApplicationDocumentEntity>()
                        .Filter("application_id", Supabase.Postgrest.Constants.Operator.Equals, applicationId.ToString())
                        .Get();

                    if (response != null && response.Models.Any())
                        return response.Models;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase document query failed, falling back to local data.");
                }
            }

            var localDocs = GetLocalDocuments();
            return localDocs.Where(d => d.ApplicationId == applicationId).ToList();
        }

        public async Task<List<ApplicationEntity>> GetAllApplicationsAsync(string? statusFilter = null, string? typeFilter = null, string? searchTerm = null)
        {
            List<ApplicationEntity> list = new();

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var query = _supabaseClient.From<ApplicationEntity>();
                    var response = await query.Order("created_at", Supabase.Postgrest.Constants.Ordering.Descending).Get();
                    if (response != null)
                        list = response.Models;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase query all failed, falling back to local data.");
                    list = GetLocalApplications();
                }
            }
            else
            {
                list = GetLocalApplications();
            }

            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                list = list.Where(a => string.Equals(a.Status, statusFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(typeFilter))
            {
                list = list.Where(a => string.Equals(a.ApplicationType, typeFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLowerInvariant();
                list = list.Where(a =>
                    a.TcNo.ToLowerInvariant().Contains(term) ||
                    a.FirstName.ToLowerInvariant().Contains(term) ||
                    a.LastName.ToLowerInvariant().Contains(term) ||
                    a.StudentNo.ToLowerInvariant().Contains(term) ||
                    a.TrackingCode.ToLowerInvariant().Contains(term)
                ).ToList();
            }

            return list.OrderByDescending(a => a.CreatedAt).ToList();
        }

        public async Task<ApplicationEntity?> GetApplicationByIdAsync(Guid id)
        {
            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var response = await _supabaseClient
                        .From<ApplicationEntity>()
                        .Filter("id", Supabase.Postgrest.Constants.Operator.Equals, id.ToString())
                        .Single();

                    if (response != null)
                        return response;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase query by id failed, checking local.");
                }
            }

            return GetLocalApplications().FirstOrDefault(a => a.Id == id);
        }

        public async Task<bool> UpdateApplicationStatusAsync(Guid id, string newStatus, string? adminNotes)
        {
            bool updated = false;

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var existing = await GetApplicationByIdAsync(id);
                    if (existing != null)
                    {
                        existing.Status = newStatus;
                        existing.AdminNotes = adminNotes;
                        existing.UpdatedAt = DateTime.UtcNow;

                        await _supabaseClient
                            .From<ApplicationEntity>()
                            .Where(x => x.Id == id)
                            .Set(x => x.Status, newStatus)
                            .SetColumn(x => x.AdminNotes, adminNotes)
                            .Set(x => x.UpdatedAt, DateTime.UtcNow)
                            .Update();
                        updated = true;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase update status failed, updating local.");
                }
            }

            // Always update local database too
            var localApps = GetLocalApplications();
            var target = localApps.FirstOrDefault(a => a.Id == id);
            if (target != null)
            {
                target.Status = newStatus;
                target.AdminNotes = adminNotes;
                target.UpdatedAt = DateTime.UtcNow;
                SaveLocalApplications(localApps);
                updated = true;
            }

            return updated;
        }

        public async Task<bool> AddAdditionalDocumentAsync(Guid applicationId, ApplicationDocumentEntity doc)
        {
            doc.ApplicationId = applicationId;
            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    await _supabaseClient.From<ApplicationDocumentEntity>().Insert(doc);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase additional doc insert failed.");
                }
            }

            var localDocs = GetLocalDocuments();
            localDocs.Add(doc);
            SaveLocalDocuments(localDocs);
            return true;
        }

        #region Stage 2: Unit Management & Assignment
        public async Task<List<UnitEntity>> GetAllUnitsAsync(string? facultyScope = null)
        {
            var units = GetLocalUnits();
            var allApps = await GetAllApplicationsAsync();

            // Synchronize assigned counts dynamically
            foreach (var u in units)
            {
                u.AssignedCount = allApps.Count(a => a.AssignedUnitId == u.Id && a.Status == "ONAYLANDI");
            }

            if (!string.IsNullOrWhiteSpace(facultyScope) && facultyScope != "ALL")
            {
                units = units.Where(u => u.FacultyScope == "GENEL" || string.Equals(u.FacultyScope, facultyScope, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return units.OrderBy(u => u.Name).ToList();
        }

        public async Task<UnitEntity?> GetUnitByIdAsync(Guid id)
        {
            var units = await GetAllUnitsAsync();
            return units.FirstOrDefault(u => u.Id == id);
        }

        public async Task<bool> SaveUnitAsync(UnitEntity unit)
        {
            var units = GetLocalUnits();
            var index = units.FindIndex(u => u.Id == unit.Id);
            if (index >= 0)
            {
                units[index] = unit;
            }
            else
            {
                units.Add(unit);
            }

            SaveLocalUnits(units);

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    await _supabaseClient.From<UnitEntity>().Upsert(unit);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase Unit Upsert failed.");
                }
            }

            return true;
        }

        public async Task<bool> DeleteUnitAsync(Guid id)
        {
            var units = GetLocalUnits();
            units.RemoveAll(u => u.Id == id);
            SaveLocalUnits(units);

            // Also unassign students that had this unit
            var allApps = GetLocalApplications();
            bool modified = false;
            foreach (var a in allApps.Where(a => a.AssignedUnitId == id))
            {
                a.AssignedUnitId = null;
                a.AssignedUnitName = null;
                a.AssignmentDate = null;
                a.AssignmentNotes = null;
                a.WorkStartDate = null;
                modified = true;
            }
            if (modified)
            {
                SaveLocalApplications(allApps);
            }

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    await _supabaseClient.From<UnitEntity>().Where(u => u.Id == id).Delete();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase Unit Delete failed.");
                }
            }

            return true;
        }

        public async Task<bool> AssignStudentToUnitAsync(Guid applicationId, Guid unitId, string? notes, DateTime? startDate)
        {
            var unit = await GetUnitByIdAsync(unitId);
            if (unit == null) return false;

            var app = await GetApplicationByIdAsync(applicationId);
            if (app == null) return false;

            app.AssignedUnitId = unit.Id;
            app.AssignedUnitName = unit.Name;
            app.AssignmentDate = DateTime.UtcNow;
            app.AssignmentNotes = notes;
            app.WorkStartDate = startDate ?? DateTime.Today.AddDays(7);
            app.UpdatedAt = DateTime.UtcNow;

            // Save local
            var localApps = GetLocalApplications();
            var target = localApps.FirstOrDefault(a => a.Id == applicationId);
            if (target != null)
            {
                target.AssignedUnitId = unit.Id;
                target.AssignedUnitName = unit.Name;
                target.AssignmentDate = DateTime.UtcNow;
                target.AssignmentNotes = notes;
                target.WorkStartDate = startDate ?? DateTime.Today.AddDays(7);
                target.UpdatedAt = DateTime.UtcNow;
                SaveLocalApplications(localApps);
            }

            // Save to Supabase if configured
            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    await _supabaseClient.From<ApplicationEntity>()
                        .Where(x => x.Id == applicationId)
                        .SetColumn(x => x.AssignedUnitId, unit.Id)
                        .SetColumn(x => x.AssignedUnitName, unit.Name)
                        .SetColumn(x => x.AssignmentDate, app.AssignmentDate)
                        .SetColumn(x => x.AssignmentNotes, app.AssignmentNotes)
                        .SetColumn(x => x.WorkStartDate, app.WorkStartDate)
                        .Set(x => x.UpdatedAt, DateTime.UtcNow)
                        .Update();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase assignment update failed.");
                }
            }

            return true;
        }

        public async Task<bool> RemoveStudentAssignmentAsync(Guid applicationId)
        {
            var app = await GetApplicationByIdAsync(applicationId);
            if (app == null) return false;

            app.AssignedUnitId = null;
            app.AssignedUnitName = null;
            app.AssignmentDate = null;
            app.AssignmentNotes = null;
            app.WorkStartDate = null;
            app.UpdatedAt = DateTime.UtcNow;

            var localApps = GetLocalApplications();
            var target = localApps.FirstOrDefault(a => a.Id == applicationId);
            if (target != null)
            {
                target.AssignedUnitId = null;
                target.AssignedUnitName = null;
                target.AssignmentDate = null;
                target.AssignmentNotes = null;
                target.WorkStartDate = null;
                target.UpdatedAt = DateTime.UtcNow;
                SaveLocalApplications(localApps);
            }

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    await _supabaseClient.From<ApplicationEntity>()
                        .Where(x => x.Id == applicationId)
                        .SetColumn(x => x.AssignedUnitId, null)
                        .SetColumn(x => x.AssignedUnitName, null)
                        .SetColumn(x => x.AssignmentDate, null)
                        .SetColumn(x => x.AssignmentNotes, null)
                        .SetColumn(x => x.WorkStartDate, null)
                        .Set(x => x.UpdatedAt, DateTime.UtcNow)
                        .Update();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase remove assignment failed.");
                }
            }

            return true;
        }

        public async Task<int> AutoAssignApprovedStudentsAsync(string? facultyScope = null)
        {
            var allApps = await GetAllApplicationsAsync();
            var unassigned = allApps.Where(a => a.Status == "ONAYLANDI" && a.AssignedUnitId == null).ToList();

            if (!string.IsNullOrWhiteSpace(facultyScope) && facultyScope != "ALL")
            {
                unassigned = unassigned.Where(a => string.Equals(a.Faculty?.Trim(), facultyScope.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (!unassigned.Any()) return 0;

            var units = await GetAllUnitsAsync();
            int assignedCount = 0;

            foreach (var student in unassigned)
            {
                // 1. Try to find unit matching student's faculty with available quota
                var targetUnit = units.FirstOrDefault(u => 
                    u.IsActive && 
                    u.AssignedCount < u.TotalQuota && 
                    string.Equals(u.FacultyScope, student.Faculty?.Trim(), StringComparison.OrdinalIgnoreCase));

                // 2. If no faculty-specific unit has quota, find a general unit with most free spots
                if (targetUnit == null)
                {
                    targetUnit = units
                        .Where(u => u.IsActive && u.FacultyScope == "GENEL" && u.AssignedCount < u.TotalQuota)
                        .OrderBy(u => (double)u.AssignedCount / Math.Max(u.TotalQuota, 1))
                        .FirstOrDefault();
                }

                // 3. Fallback: Any active unit with remaining quota
                if (targetUnit == null)
                {
                    targetUnit = units
                        .Where(u => u.IsActive && u.AssignedCount < u.TotalQuota)
                        .OrderBy(u => (double)u.AssignedCount / Math.Max(u.TotalQuota, 1))
                        .FirstOrDefault();
                }

                if (targetUnit != null)
                {
                    await AssignStudentToUnitAsync(
                        student.Id, 
                        targetUnit.Id, 
                        $"Sistem Akıllı Dağıtım Algoritması ile otomatik atandı. ({DateTime.Now:dd.MM.yyyy HH:mm})", 
                        DateTime.Today.AddDays(7));

                    targetUnit.AssignedCount++;
                    assignedCount++;
                }
            }

            return assignedCount;
        }
        #endregion

        #region Stage 3: Öğrenci Kimlik ve Veritabanı Yönetimi
        public async Task<StudentEntity?> AuthenticateStudentAsync(string email, string password)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                return null;

            var cleanEmail = email.Trim().ToLowerInvariant();
            var cleanPass = password.Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(cleanEmail, @"^[0-9]{9}$"))
            {
                var account = (await GetAllStudentsAsync()).FirstOrDefault(s => s.StudentNo == cleanEmail);
                cleanEmail = account?.StudentEmail.ToLowerInvariant() ?? $"{cleanEmail}@ogr.selcuk.edu.tr";
            }

            // 1. Check Supabase if configured
            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var response = await _supabaseClient.From<StudentEntity>()
                        .Where(x => x.StudentEmail == cleanEmail)
                        .Get();

                    var matched = response.Models.FirstOrDefault();
                    if (matched != null && StudentPassword.Verify(matched.Password,cleanPass))
                    {
                        if(!StudentPassword.IsHash(matched.Password)) {
                            matched.Password=StudentPassword.Hash(cleanPass);
                            await _supabaseClient.From<StudentEntity>().Where(x=>x.Id==matched.Id).Set(x=>x.Password,matched.Password).Update();
                        }
                        matched.LastLogin = DateTime.UtcNow;
                        await _supabaseClient.From<StudentEntity>()
                            .Where(x => x.Id == matched.Id)
                            .SetColumn(x => x.LastLogin, DateTime.UtcNow)
                            .Update();

                        // Keep local synchronized
                        var localList = GetLocalStudents();
                        var idx = localList.FindIndex(s => s.StudentEmail.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0)
                        {
                            localList[idx] = matched;
                        }
                        else
                        {
                            localList.Add(matched);
                        }
                        SaveLocalStudents(localList);

                        return matched;
                    }
                    return null;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase student authenticate error. Authentication denied.");
                    return null;
                }
            }

            // 2. Fallback to local students.json
            var students = GetLocalStudents();
            var student = students.FirstOrDefault(s => 
                s.StudentEmail.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase) && 
                StudentPassword.Verify(s.Password,cleanPass));

            if (student != null)
            {
                if(!StudentPassword.IsHash(student.Password)) student.Password=StudentPassword.Hash(cleanPass);
                student.LastLogin = DateTime.UtcNow;
                SaveLocalStudents(students);
                return student;
            }

            return null;
        }

        public async Task<StudentEntity?> GetStudentByEmailAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return null;
            var cleanEmail = email.Trim().ToLowerInvariant();

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var response = await _supabaseClient.From<StudentEntity>()
                        .Where(x => x.StudentEmail == cleanEmail)
                        .Get();
                    var found = response.Models.FirstOrDefault();
                    if (found != null) return found;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase get student by email error.");
                }
            }

            var local = GetLocalStudents();
            return local.FirstOrDefault(s => s.StudentEmail.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));
        }

        public async Task<bool> RegisterStudentAsync(StudentEntity student)
        {
            if (student == null || string.IsNullOrWhiteSpace(student.StudentEmail))
                return false;

            student.StudentEmail = student.StudentEmail.Trim().ToLowerInvariant();
            if (student.Id == Guid.Empty) student.Id = Guid.NewGuid();
            if (student.CreatedAt == default) student.CreatedAt = DateTime.UtcNow;
            if(!StudentPassword.IsHash(student.Password)) student.Password=StudentPassword.Hash(student.Password);

            // Check if already registered
            var localList = GetLocalStudents();
            if (localList.Any(s => s.StudentEmail.Equals(student.StudentEmail, StringComparison.OrdinalIgnoreCase) ||
                                  (!string.IsNullOrWhiteSpace(student.TcNo) && s.TcNo == student.TcNo) ||
                                  (!string.IsNullOrWhiteSpace(student.StudentNo) && s.StudentNo == student.StudentNo)))
            {
                return false; // Already exists
            }

            localList.Add(student);
            SaveLocalStudents(localList);

            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    await _supabaseClient.From<StudentEntity>().Insert(student);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase student registration insert failed, local record saved.");
                }
            }

            return true;
        }

        public async Task<List<StudentEntity>> GetAllStudentsAsync()
        {
            if (IsConfigured && _supabaseClient != null)
            {
                try
                {
                    var response = await _supabaseClient.From<StudentEntity>().Get();
                    if (response.Models.Any())
                        return response.Models.OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToList();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Supabase get all students error, reading local.");
                }
            }

            return GetLocalStudents().OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToList();
        }
        #endregion

        #region Local Storage Helper Methods
        private void SaveLocalShadow(ApplicationEntity app, List<ApplicationDocumentEntity> docs)
        {
            var apps = GetLocalApplications();
            apps.RemoveAll(a => a.Id == app.Id);
            apps.Add(app);
            SaveLocalApplications(apps);

            var allDocs = GetLocalDocuments();
            allDocs.RemoveAll(d => d.ApplicationId == app.Id);
            allDocs.AddRange(docs);
            SaveLocalDocuments(allDocs);
        }

        private List<ApplicationEntity> GetLocalApplications()
        {
            var filePath = Path.Combine(_localDbPath, "applications.json");
            if (!File.Exists(filePath))
                return new List<ApplicationEntity>();

            try
            {
                var json = File.ReadAllText(filePath);
                return JsonSerializer.Deserialize<List<ApplicationEntity>>(json) ?? new List<ApplicationEntity>();
            }
            catch
            {
                return new List<ApplicationEntity>();
            }
        }

        private void SaveLocalApplications(List<ApplicationEntity> list)
        {
            var filePath = Path.Combine(_localDbPath, "applications.json");
            var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }

        private List<ApplicationDocumentEntity> GetLocalDocuments()
        {
            var filePath = Path.Combine(_localDbPath, "documents.json");
            if (!File.Exists(filePath))
                return new List<ApplicationDocumentEntity>();

            try
            {
                var json = File.ReadAllText(filePath);
                return JsonSerializer.Deserialize<List<ApplicationDocumentEntity>>(json) ?? new List<ApplicationDocumentEntity>();
            }
            catch
            {
                return new List<ApplicationDocumentEntity>();
            }
        }

        private void SaveLocalDocuments(List<ApplicationDocumentEntity> list)
        {
            var filePath = Path.Combine(_localDbPath, "documents.json");
            var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }

        private List<UnitEntity> GetLocalUnits()
        {
            var filePath = Path.Combine(_localDbPath, "units.json");
            if (!File.Exists(filePath))
            {
                var defaults = GetDefaultUnits();
                SaveLocalUnits(defaults);
                return defaults;
            }

            try
            {
                var json = File.ReadAllText(filePath);
                var units = JsonSerializer.Deserialize<List<UnitEntity>>(json);
                if (units == null || !units.Any())
                {
                    var defaults = GetDefaultUnits();
                    SaveLocalUnits(defaults);
                    return defaults;
                }
                return units;
            }
            catch
            {
                return GetDefaultUnits();
            }
        }

        private void SaveLocalUnits(List<UnitEntity> list)
        {
            var filePath = Path.Combine(_localDbPath, "units.json");
            var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }

        private List<UnitEntity> GetDefaultUnits()
        {
            return new List<UnitEntity>
            {
                new UnitEntity
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Name = "Sağlık, Kültür ve Spor Daire Başkanlığı (SKS)",
                    Code = "SKS-01",
                    Category = "Daire Başkanlığı",
                    FacultyScope = "GENEL",
                    TotalQuota = 35,
                    SupervisorName = "Ahmet Hakan KAYA",
                    SupervisorTitle = "Şube Müdürü",
                    SupervisorEmail = "sks@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 25 00",
                    WorkLocation = "Alaeddin Keykubat Kampüsü SKS Binası Zemin Kat",
                    Description = "Öğrenci kulüpleri, spor tesisleri, sosyal alanlar ve yemekhane operasyonları destek personeli."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    Name = "Bilgi İşlem Daire Başkanlığı",
                    Code = "BIDB-01",
                    Category = "Daire Başkanlığı",
                    FacultyScope = "GENEL",
                    TotalQuota = 20,
                    SupervisorName = "Mustafa ÇETİN",
                    SupervisorTitle = "Sistem ve Ağ Yöneticisi",
                    SupervisorEmail = "bidb@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 24 50",
                    WorkLocation = "Rektörlük Binası Bilgi İşlem Merkezi",
                    Description = "Kampüs içi ağ, donanım destek, web güncellemeleri ve laboratuvar teknik asistanlığı."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                    Name = "Merkez Kütüphane ve Dokümantasyon Daire Bşk.",
                    Code = "KUTUP-01",
                    Category = "Kütüphane",
                    FacultyScope = "GENEL",
                    TotalQuota = 25,
                    SupervisorName = "Ayşe GÜLER",
                    SupervisorTitle = "Kütüphane Şefi",
                    SupervisorEmail = "kutuphane@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 24 20",
                    WorkLocation = "Alaeddin Keykubat Kampüsü Merkez Kütüphanesi",
                    Description = "Kitap tasnifi, ödünç-iade bankosu rehberliği, dijital arşivleme ve okuma salonu düzeni."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
                    Name = "Öğrenci İşleri Daire Başkanlığı",
                    Code = "OIDB-01",
                    Category = "Daire Başkanlığı",
                    FacultyScope = "GENEL",
                    TotalQuota = 20,
                    SupervisorName = "Süleyman DOĞAN",
                    SupervisorTitle = "Şube Müdürü",
                    SupervisorEmail = "oidb@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 23 40",
                    WorkLocation = "Rektörlük Ek Bina A Blok 1. Kat",
                    Description = "Öğrenci evrak arşivleme, başvuru karşılama, mezuniyet ve kayıt destek bürosu."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("55555555-5555-5555-5555-555555555555"),
                    Name = "Mühendislik ve Doğa Bilimleri Fakültesi Laboratuvarları",
                    Code = "MUH-LAB-01",
                    Category = "Laboratuvar / Araştırma Merkezi",
                    FacultyScope = "Mühendislik ve Doğa Bilimleri Fakültesi",
                    TotalQuota = 15,
                    SupervisorName = "Dr. Öğr. Üyesi Mehmet ÖZTÜRK",
                    SupervisorTitle = "Laboratuvar Koordinatörü",
                    SupervisorEmail = "muhlab@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 21 10",
                    WorkLocation = "Mühendislik Fakültesi B Blok Zemin Kat Laboratuvarları",
                    Description = "Bilgisayar, elektrik-elektronik, makine ve kimya lab hazırlıkları ve envanter kontrolü."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("66666666-6666-6666-6666-666666666666"),
                    Name = "İktisadi ve İdari Bilimler Fakültesi Öğrenci İşleri",
                    Code = "IIBF-SEK-01",
                    Category = "Fakülte Sekreterliği",
                    FacultyScope = "İktisadi ve İdari Bilimler Fakültesi",
                    TotalQuota = 12,
                    SupervisorName = "Fatma YILDIZ",
                    SupervisorTitle = "Fakülte Sekreteri",
                    SupervisorEmail = "iibf@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 30 15",
                    WorkLocation = "İİBF Dekanlık Giriş Katı",
                    Description = "Fakülte evrak akışı, staj evrak kontrolü ve öğrenci danışma bürosu."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("77777777-7777-7777-7777-777777777777"),
                    Name = "Selçuk Üniversitesi Tıp Fakültesi Hastanesi İdari Birimleri",
                    Code = "TIP-HAST-01",
                    Category = "Rektörlük Birimi",
                    FacultyScope = "Tıp Fakültesi",
                    TotalQuota = 25,
                    SupervisorName = "İsmail Hakkı TEKİN",
                    SupervisorTitle = "Hastane Müdür Yardımcısı",
                    SupervisorEmail = "tiphastane@selcuk.edu.tr",
                    SupervisorPhone = "0332 224 40 00",
                    WorkLocation = "Tıp Fakültesi Hastanesi İdari Hizmet Binası",
                    Description = "Hasta danışma, poliklinik arşivleme ve evrak dağıtım asistanlığı."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("88888888-8888-8888-8888-888888888888"),
                    Name = "İletişim Fakültesi Medya Merkezi & Stüdyoları",
                    Code = "ILET-MEDYA-01",
                    Category = "Laboratuvar / Araştırma Merkezi",
                    FacultyScope = "İletişim Fakültesi",
                    TotalQuota = 10,
                    SupervisorName = "Serdar DEMİR",
                    SupervisorTitle = "Stüdyo Yöneticisi",
                    SupervisorEmail = "iletisim@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 36 20",
                    WorkLocation = "İletişim Fakültesi Yayın Stüdyoları",
                    Description = "Haber bülteni hazırlama, üniversite etkinlik fotoğraf/video çekimi ve kurgu desteği."
                },
                new UnitEntity
                {
                    Id = Guid.Parse("99999999-9999-9999-9999-999999999999"),
                    Name = "Rektörlük Genel Evrak ve Yazı İşleri Müdürlüğü",
                    Code = "REK-YAZI-01",
                    Category = "Rektörlük Birimi",
                    FacultyScope = "GENEL",
                    TotalQuota = 10,
                    SupervisorName = "Zeynep KARACA",
                    SupervisorTitle = "Yazı İşleri Müdürü",
                    SupervisorEmail = "yaziisleri@selcuk.edu.tr",
                    SupervisorPhone = "0332 223 20 10",
                    WorkLocation = "Rektörlük Binası 1. Kat",
                    Description = "Resmi yazışma tasnifi, arşivleme ve kargo/posta kabul asistanlığı."
                }
            };
        }

        private List<StudentEntity> GetLocalStudents()
        {
            var filePath = Path.Combine(_localDbPath, "students.json");
            if (!File.Exists(filePath))
            {
                var defaults = GetDefaultStudents();
                SaveLocalStudents(defaults);
                return defaults;
            }

            try
            {
                var json = File.ReadAllText(filePath);
                var students = JsonSerializer.Deserialize<List<StudentEntity>>(json);
                return students ?? throw new InvalidDataException("Öğrenci hesap dosyası geçersiz; veri korunarak işlem durduruldu.");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("Öğrenci hesap dosyası okunamadı; üzerine yazılmadı.",ex);
            }
        }

        private void SaveLocalStudents(List<StudentEntity> list)
        {
            foreach(var student in list) if(!StudentPassword.IsHash(student.Password)) student.Password=StudentPassword.Hash(student.Password);
            var filePath = Path.Combine(_localDbPath, "students.json");
            var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
            var temp=filePath+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp,filePath,true);
        }

        private List<StudentEntity> GetDefaultStudents() => new();
        #endregion
    }
}

