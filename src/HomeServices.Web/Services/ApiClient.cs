using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using System.Net.Http.Json;
using System.Text.Json;
using HomeServices.Shared.Contracts;

namespace HomeServices.Web.Services;

public class SessionState
{
    private const string StorageKey = "sevasetu_session_v1";
    private static readonly JsonSerializerOptions StorageJsonOpts = new(JsonSerializerDefaults.Web);

    private readonly IJSRuntime _js;
    private bool _restored;
    private bool _restoring;

    public SessionState(IJSRuntime js) => _js = js;

    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public AuthResponse? User { get; set; }
    public CityDto? SelectedCity { get; set; }
    public LocalityDto? SelectedLocality { get; set; }
    public List<ServiceDto> Cart { get; set; } = new();
    public bool IsAuthenticated => User != null && !string.IsNullOrWhiteSpace(AccessToken);
    public bool IsAdmin => User?.Role == "Admin";
    public bool IsProfessional => User?.Role == "Professional";
    public bool IsCustomer => User?.Role == "Customer";

    public event Action? Changed;

    public void Notify()
    {
        Changed?.Invoke();
        if (_restored && !_restoring) _ = PersistAsync();
    }

    public async Task RestoreAsync()
    {
        if (_restored) return;
        _restoring = true;
        try
        {
            var json = await _js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            if (!string.IsNullOrWhiteSpace(json))
            {
                var snap = JsonSerializer.Deserialize<PersistedSession>(json, StorageJsonOpts);
                if (snap != null)
                {
                    AccessToken = snap.AccessToken;
                    RefreshToken = snap.RefreshToken;
                    User = snap.User;
                    Cart = snap.Cart ?? new List<ServiceDto>();
                    SelectedCity = snap.SelectedCity;
                    SelectedLocality = snap.SelectedLocality;
                }
            }
        }
        catch
        {
            // Ignore storage read failures (private browsing, disconnected circuit, etc.)
        }
        finally
        {
            _restoring = false;
            _restored = true;
        }
        Changed?.Invoke();
    }

    private async Task PersistAsync()
    {
        try
        {
            var snap = new PersistedSession
            {
                AccessToken = AccessToken,
                RefreshToken = RefreshToken,
                User = User,
                Cart = Cart,
                SelectedCity = SelectedCity,
                SelectedLocality = SelectedLocality
            };
            var json = JsonSerializer.Serialize(snap, StorageJsonOpts);
            await _js.InvokeVoidAsync("localStorage.setItem", StorageKey, json);
        }
        catch
        {
            // Ignore storage write failures during circuit teardown
        }
    }

    private sealed class PersistedSession
    {
        public string? AccessToken { get; set; }
        public string? RefreshToken { get; set; }
        public AuthResponse? User { get; set; }
        public List<ServiceDto>? Cart { get; set; }
        public CityDto? SelectedCity { get; set; }
        public LocalityDto? SelectedLocality { get; set; }
    }
}

public class ApiResult<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Message { get; set; }
    public HttpStatusCode StatusCode { get; set; }
}

public class ApiClient
{
    private readonly IHttpClientFactory _factory;
    private readonly SessionState _session;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public ApiClient(IHttpClientFactory factory, SessionState session)
    { _factory = factory; _session = session; }

    private HttpClient Client()
    {
        var c = _factory.CreateClient("Api");
        if (!string.IsNullOrWhiteSpace(_session.AccessToken))
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _session.AccessToken);
        return c;
    }

    public async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body = null, bool allowRefresh = true)
    {
        try
        {
            using var c = Client();
            using var req = new HttpRequestMessage(method, url);
            if (body != null) req.Content = JsonContent.Create(body, options: JsonOpts);
            using var resp = await c.SendAsync(req);
            var text = await resp.Content.ReadAsStringAsync();

            if (resp.StatusCode == HttpStatusCode.Unauthorized && allowRefresh && !string.IsNullOrWhiteSpace(_session.RefreshToken))
            {
                var refreshed = await TryRefreshAsync();
                if (refreshed)
                    return await SendAsync<T>(method, url, body, allowRefresh: false);

                Logout();
                return new ApiResult<T> { Success = false, Message = "Session expired. Please log in again.", StatusCode = HttpStatusCode.Unauthorized };
            }

            if (string.IsNullOrWhiteSpace(text))
                return new ApiResult<T> { Success = resp.IsSuccessStatusCode, StatusCode = resp.StatusCode, Message = resp.IsSuccessStatusCode ? null : (resp.StatusCode == HttpStatusCode.Unauthorized ? "Session expired. Please log in again." : "Empty response from API.") };

            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                bool ok = resp.IsSuccessStatusCode && (root.TryGetProperty("success", out var s) ? s.GetBoolean() : true);
                string? msg = root.TryGetProperty("message", out var m) ? m.GetString() : null;
                if (!ok && string.IsNullOrWhiteSpace(msg) && root.TryGetProperty("detail", out var d)) msg = d.GetString();
                T? data = default;
                if (ok && root.TryGetProperty("data", out var dataEl) && dataEl.ValueKind != JsonValueKind.Null)
                {
                    var dataText = dataEl.GetRawText();
                    data = JsonSerializer.Deserialize<T>(dataText, JsonOpts);
                }
                else if (!ok && typeof(T) == typeof(object))
                {
                    data = (T)(object)text;
                }
                return new ApiResult<T> { Success = ok, Data = data, Message = msg, StatusCode = resp.StatusCode };
            }
            catch (JsonException)
            {
                return new ApiResult<T> { Success = false, Message = text, StatusCode = resp.StatusCode };
            }
        }
        catch (Exception ex)
        {
            return new ApiResult<T> { Success = false, Message = $"Could not reach API: {ex.Message}", StatusCode = HttpStatusCode.ServiceUnavailable };
        }
    }

    private async Task<bool> TryRefreshAsync()
    {
        try
        {
            var refreshToken = _session.RefreshToken;
            if (string.IsNullOrWhiteSpace(refreshToken)) return false;

            using var c = _factory.CreateClient("Api");
            using var resp = await c.PostAsJsonAsync("api/v1/auth/refresh", new { refreshToken }, JsonOpts);
            var text = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode || string.IsNullOrWhiteSpace(text)) return false;

            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (!(root.TryGetProperty("success", out var s) && s.GetBoolean())) return false;
            if (!root.TryGetProperty("data", out var dataEl) || dataEl.ValueKind == JsonValueKind.Null) return false;

            var auth = JsonSerializer.Deserialize<AuthResponse>(dataEl.GetRawText(), JsonOpts);
            if (auth == null || string.IsNullOrWhiteSpace(auth.AccessToken)) return false;

            ApplyAuth(auth);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string Q(params (string k, object? v)[] items) =>
        "?" + string.Join("&", items.Where(i => i.v != null).Select(i => $"{Uri.EscapeDataString(i.k)}={Uri.EscapeDataString(i.v!.ToString()!)}"));

    public Task<ApiResult<List<CityDto>>> Cities() => SendAsync<List<CityDto>>(HttpMethod.Get, "api/v1/locations/cities");
    public Task<ApiResult<List<LocalityDto>>> Localities(Guid cityId) => SendAsync<List<LocalityDto>>(HttpMethod.Get, $"api/v1/locations/cities/{cityId}/localities");
    public Task<ApiResult<List<CategoryDto>>> Categories() => SendAsync<List<CategoryDto>>(HttpMethod.Get, "api/v1/catalog/categories");
    public Task<ApiResult<List<ServiceDto>>> Services(string? q = null, Guid? categoryId = null) => SendAsync<List<ServiceDto>>(HttpMethod.Get, "api/v1/catalog/services" + Q(("q", q), ("categoryId", categoryId)));
    public Task<ApiResult<ServiceDetailDto>> ServiceDetail(string slug) => SendAsync<ServiceDetailDto>(HttpMethod.Get, $"api/v1/catalog/services/{slug}");

    public async Task<ApiResult<AuthResponse>> Login(string emailOrPhone, string password)
    {
        var r = await SendAsync<AuthResponse>(HttpMethod.Post, "api/v1/auth/login", new LoginRequest(emailOrPhone, password));
        if (r.Success && r.Data != null) ApplyAuth(r.Data);
        return r;
    }

    public async Task<ApiResult<AuthResponse>> Register(RegisterRequest req)
    {
        var r = await SendAsync<AuthResponse>(HttpMethod.Post, "api/v1/auth/register", req);
        if (r.Success && r.Data != null) ApplyAuth(r.Data);
        return r;
    }

    private void ApplyAuth(AuthResponse auth)
    {
        _session.AccessToken = auth.AccessToken;
        _session.RefreshToken = auth.RefreshToken;
        _session.User = auth;
        _session.Notify();
    }

    public void Logout()
    {
        _session.AccessToken = null;
        _session.RefreshToken = null;
        _session.User = null;
        _session.Notify();
    }

    public Task<ApiResult<UserProfileDto>> Me() => SendAsync<UserProfileDto>(HttpMethod.Get, "api/v1/me");
    public Task<ApiResult<List<AddressDto>>> Addresses() => SendAsync<List<AddressDto>>(HttpMethod.Get, "api/v1/me/addresses");
    public Task<ApiResult<AddressDto>> SaveAddress(UpsertAddressRequest req) => SendAsync<AddressDto>(HttpMethod.Post, "api/v1/me/addresses", req);
    public Task<ApiResult<BookingSummaryDto>> CreateBooking(CreateBookingRequest req) => SendAsync<BookingSummaryDto>(HttpMethod.Post, "api/v1/bookings", req);
    public Task<ApiResult<List<BookingSummaryDto>>> MyBookings() => SendAsync<List<BookingSummaryDto>>(HttpMethod.Get, "api/v1/bookings/my");
    public Task<ApiResult<BookingDetailDto>> Booking(Guid id) => SendAsync<BookingDetailDto>(HttpMethod.Get, $"api/v1/bookings/{id}");
    public Task<ApiResult<object>> CancelBooking(Guid id, string? reason) => SendAsync<object>(HttpMethod.Post, $"api/v1/bookings/{id}/cancel", new UpdateBookingStatusRequest("Cancelled", reason));
    public Task<ApiResult<JsonElement>> CreateOrder(Guid bookingId) => SendAsync<JsonElement>(HttpMethod.Post, $"api/v1/payments/create-order/{bookingId}");
    public Task<ApiResult<JsonElement>> VerifyPayment(Guid bookingId, object req) => SendAsync<JsonElement>(HttpMethod.Post, $"api/v1/payments/verify/{bookingId}", req);
    public Task<ApiResult<JsonElement>> AvailablePros(Guid cityId, Guid? localityId, Guid serviceId, DateOnly date, TimeOnly start) =>
        SendAsync<JsonElement>(HttpMethod.Get, $"api/v1/professionals/available" + Q(("cityId", cityId), ("localityId", localityId), ("serviceId", serviceId), ("date", date.ToString("yyyy-MM-dd")), ("start", start.ToString("HH:mm"))));
    public Task<ApiResult<CouponValidationDto>> ValidateCoupon(string code, decimal amount, Guid? cityId) =>
        SendAsync<CouponValidationDto>(HttpMethod.Post, "api/v1/coupons/validate", new ValidateCouponRequest(code, amount, cityId));
    public Task<ApiResult<List<NotificationDto>>> Notifications() => SendAsync<List<NotificationDto>>(HttpMethod.Get, "api/v1/notifications");
    public Task<ApiResult<JsonElement>> Dashboard() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/dashboard");
    public Task<ApiResult<JsonElement>> ProfessionalDashboard() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/professionals/me/dashboard");
    public Task<ApiResult<JsonElement>> ReportsSummary(DateOnly? from = null, DateOnly? to = null) =>
        SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/reports/summary" + Q(("from", from?.ToString("yyyy-MM-dd")), ("to", to?.ToString("yyyy-MM-dd"))));
    public Task<ApiResult<List<SupportTicketDto>>> Tickets() => SendAsync<List<SupportTicketDto>>(HttpMethod.Get, "api/v1/support/tickets");
    public Task<ApiResult<SupportTicketDto>> CreateTicket(CreateTicketRequest req) => SendAsync<SupportTicketDto>(HttpMethod.Post, "api/v1/support/tickets", req);
    public Task<ApiResult<JsonElement>> TicketMessages(Guid id) => SendAsync<JsonElement>(HttpMethod.Get, $"api/v1/support/tickets/{id}/messages");
    public Task<ApiResult<object>> AddTicketMessage(Guid id, string message) => SendAsync<object>(HttpMethod.Post, $"api/v1/support/tickets/{id}/messages", new AddTicketMessageRequest(message));
    public Task<ApiResult<object>> UpdateTicketStatus(Guid id, string status) => SendAsync<object>(HttpMethod.Put, $"api/v1/support/tickets/{id}/status", status);
    public Task<ApiResult<object>> MarkNotificationsRead(Guid? id = null, bool all = true) => SendAsync<object>(HttpMethod.Post, "api/v1/notifications/read", new { notificationId = id, all });
    public Task<ApiResult<JsonElement>> AdminBookings() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/bookings");
    public Task<ApiResult<JsonElement>> AdminProfessionals(string? status = null) => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/professionals" + Q(("status", status)));
    public Task<ApiResult<JsonElement>> AdminCustomers() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/customers");
    public Task<ApiResult<JsonElement>> AdminCategories() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/categories");
    public Task<ApiResult<JsonElement>> AdminCoupons() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/coupons");
    public Task<ApiResult<object>> CreateCategory(CreateCategoryRequest req) => SendAsync<object>(HttpMethod.Post, "api/v1/admin/categories", req);
    public Task<ApiResult<object>> CreateService(CreateServiceRequest req) => SendAsync<object>(HttpMethod.Post, "api/v1/admin/services", req);
    public Task<ApiResult<object>> CreateCity(CreateCityRequest req) => SendAsync<object>(HttpMethod.Post, "api/v1/admin/cities", req);
    public Task<ApiResult<object>> CreateLocality(CreateLocalityRequest req) => SendAsync<object>(HttpMethod.Post, "api/v1/admin/localities", req);
    public Task<ApiResult<object>> CreateCoupon(object req) => SendAsync<object>(HttpMethod.Post, "api/v1/admin/coupons", req);
    public Task<ApiResult<object>> AssignProfessional(Guid bookingId, Guid professionalProfileId) =>
        SendAsync<object>(HttpMethod.Post, $"api/v1/admin/bookings/{bookingId}/assign", new AssignProfessionalRequest(professionalProfileId));
    public Task<ApiResult<object>> UpdateBookingStatus(Guid bookingId, string status, string? notes) =>
        SendAsync<object>(HttpMethod.Post, $"api/v1/bookings/{bookingId}/status", new UpdateBookingStatusRequest(status, notes));
    public Task<ApiResult<JsonElement>> PendingDocuments() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/admin/documents/pending");
    public Task<ApiResult<object>> ReviewDocument(Guid id, bool approve, string? notes) =>
        SendAsync<object>(HttpMethod.Put, $"api/v1/admin/documents/{id}/review", new { approve, notes });
    public Task<ApiResult<JsonElement>> MyDocuments() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/professionals/me/documents");
    public Task<ApiResult<object>> SetAvailability(string status, object slots) =>
        SendAsync<object>(HttpMethod.Put, "api/v1/professionals/me/availability", new { status, slots });
    public Task<ApiResult<object>> AddServiceArea(Guid cityId, Guid? localityId, string? pincode) =>
        SendAsync<object>(HttpMethod.Post, "api/v1/professionals/me/service-areas", new { cityId, localityId, pincode });
    public Task<ApiResult<JsonElement>> MyServiceAreas() => SendAsync<JsonElement>(HttpMethod.Get, "api/v1/professionals/me/service-areas");
    public Task<ApiResult<object>> DeleteServiceArea(Guid id) =>
        SendAsync<object>(HttpMethod.Delete, $"api/v1/professionals/me/service-areas/{id}");
    public Task<ApiResult<object>> ApproveProfessional(Guid id) => SendAsync<object>(HttpMethod.Post, $"api/v1/professionals/{id}/approve");
    public Task<ApiResult<object>> SuspendProfessional(Guid id) => SendAsync<object>(HttpMethod.Post, $"api/v1/professionals/{id}/suspend");
    public Task<ApiResult<object>> SubmitReview(Guid bookingId, int rating, string? comment) =>
        SendAsync<object>(HttpMethod.Post, "api/v1/reviews", new CreateReviewRequest(bookingId, rating, comment));
    public Task<ApiResult<List<ReviewDto>>> MyReviews() => SendAsync<List<ReviewDto>>(HttpMethod.Get, "api/v1/reviews/mine");
    public Task<ApiResult<List<RefundDto>>> Refunds() => SendAsync<List<RefundDto>>(HttpMethod.Get, "api/v1/refunds");
    public Task<ApiResult<object>> CreateRefund(Guid bookingId, decimal amount, string reason) =>
        SendAsync<object>(HttpMethod.Post, "api/v1/refunds", new CreateRefundRequest(bookingId, amount, reason));
    public Task<ApiResult<object>> Broadcast(string title, string message, string category, string? role) =>
        SendAsync<object>(HttpMethod.Post, "api/v1/notifications/broadcast", new { title, message, category, role });
    public Task<ApiResult<UserProfileDto>> UpdateProfile(UpdateProfileRequest req) => SendAsync<UserProfileDto>(HttpMethod.Put, "api/v1/me", req);
    public Task<ApiResult<object>> DeleteAddress(Guid id) => SendAsync<object>(HttpMethod.Delete, $"api/v1/me/addresses/{id}");
    public Task<ApiResult<object>> OtpSend(string phone) => SendAsync<object>(HttpMethod.Post, "api/v1/auth/otp/send", new OtpRequest(phone));
    public Task<ApiResult<object>> OtpVerify(string phone, string code) =>
        SendAsync<object>(HttpMethod.Post, "api/v1/auth/otp/verify", new OtpVerifyRequest(phone, code));

    public async Task<(byte[] bytes, string contentType)?> DownloadAsync(string url)
    {
        try
        {
            using var c = Client();
            using var resp = await c.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;
            var bytes = await resp.Content.ReadAsByteArrayAsync();
            return (bytes, resp.Content.Headers.ContentType?.MediaType ?? "application/octet-stream");
        }
        catch { return null; }
    }

    public async Task<ApiResult<object>> UploadDocument(string documentType, IBrowserFile file)
    {
        try
        {
            byte[] bytes;
            await using (var stream = file.OpenReadStream(5 * 1024 * 1024))
            {
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                bytes = ms.ToArray();
            }

            for (int attempt = 0; attempt < 2; attempt++)
            {
                using var c = Client();
                using var content = new MultipartFormDataContent();
                content.Add(new StringContent(documentType), "documentType");
                using var fileContent = new ByteArrayContent(bytes);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue(
                    string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);
                content.Add(fileContent, "file", Path.GetFileName(file.Name));

                using var resp = await c.PostAsync("api/v1/professionals/me/documents/upload", content);
                var text = await resp.Content.ReadAsStringAsync();

                if (resp.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
                {
                    if (await TryRefreshAsync()) continue;
                    return new ApiResult<object> { Success = false, Message = "Session expired. Please log in again.", StatusCode = HttpStatusCode.Unauthorized };
                }

                if (string.IsNullOrWhiteSpace(text))
                    return new ApiResult<object> { Success = resp.IsSuccessStatusCode, StatusCode = resp.StatusCode, Message = resp.IsSuccessStatusCode ? "Uploaded" : $"Upload failed ({(int)resp.StatusCode})." };

                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                bool ok = resp.IsSuccessStatusCode && root.TryGetProperty("success", out var s) && s.GetBoolean();
                string? msg = root.TryGetProperty("message", out var m) ? m.GetString() : null;
                return new ApiResult<object> { Success = ok, Message = msg, StatusCode = resp.StatusCode };
            }

            return new ApiResult<object> { Success = false, Message = "Upload failed.", StatusCode = HttpStatusCode.ServiceUnavailable };
        }
        catch (Exception ex)
        {
            return new ApiResult<object> { Success = false, Message = ex.Message, StatusCode = HttpStatusCode.ServiceUnavailable };
        }
    }
}
