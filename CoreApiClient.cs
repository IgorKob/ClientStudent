using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ClientStudent;

public sealed record StudentProfile(
    string Id,
    string Username,
    string DisplayName,
    string Status,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset? ExpiresAt);

public sealed class CoreApiException : Exception
{
    public CoreApiException(string message, string? code = null, HttpStatusCode? statusCode = null, Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
        StatusCode = statusCode;
    }

    public string? Code { get; }

    public HttpStatusCode? StatusCode { get; }
}

public sealed class CoreApiClient : IDisposable
{
    public const string DefaultUrl = "https://48.102.49.100:7443/";
    public const string DefaultPinSha256 = "951F169938DFA02AD06ED3EFBEE8DE47C9039F9920B49E1A9228F2D2FBE11350";

    private readonly HttpClient _http;
    private string? _token;

    public CoreApiClient(string? url = null, string? pinSha256 = null)
    {
        var address = string.IsNullOrWhiteSpace(url) ? Environment.GetEnvironmentVariable("CLIENTSTUDENT_URL") : url;
        if (string.IsNullOrWhiteSpace(address)) address = DefaultUrl;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var baseAddress) ||
            baseAddress.Scheme is not ("http" or "https"))
        {
            throw new ArgumentException("Адрес сервера должен начинаться с https:// (http:// допустим только для 127.0.0.1).");
        }

        if (baseAddress.Scheme == Uri.UriSchemeHttp && !baseAddress.IsLoopback)
        {
            throw new ArgumentException("Незащищённый HTTP разрешён только для локального сервера.");
        }

        if (!baseAddress.AbsoluteUri.EndsWith('/')) baseAddress = new Uri(baseAddress.AbsoluteUri + "/");
        BaseAddress = baseAddress;
        var handler = new HttpClientHandler();
        if (baseAddress.Scheme == Uri.UriSchemeHttps)
        {
            var expectedPin = string.IsNullOrWhiteSpace(pinSha256)
                ? Environment.GetEnvironmentVariable("CLIENTSTUDENT_PIN_SHA256")
                : pinSha256;
            if (string.IsNullOrWhiteSpace(expectedPin)) expectedPin = DefaultPinSha256;
            expectedPin = expectedPin.Trim().ToUpperInvariant();
            handler.ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
            {
                if (certificate is null) return false;
                var actualPin = Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));
                return CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(actualPin),
                    Encoding.ASCII.GetBytes(expectedPin));
            };
        }

        _http = new HttpClient(handler, disposeHandler: true)
        {
            BaseAddress = BaseAddress,
            Timeout = TimeSpan.FromSeconds(15),
        };
    }

    public Uri BaseAddress { get; }

    public StudentProfile? CurrentStudent { get; private set; }

    public bool IsAuthenticated => _token is not null;

    public async Task<StudentProfile> LoginAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Post, "api/v1/student/auth/login",
            new { username, password }, cancellationToken).ConfigureAwait(false);
        return ApplyAuth(document.RootElement);
    }

    public async Task<StudentProfile> RegisterAsync(
        string username,
        string password,
        string? displayName,
        CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Post, "api/v1/student/auth/register",
            new { username, password, displayName }, cancellationToken).ConfigureAwait(false);
        return ApplyAuth(document.RootElement);
    }

    public async Task<StudentProfile> GetMeAsync(CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Get, "api/v1/student/auth/me", null, cancellationToken)
            .ConfigureAwait(false);
        var root = document.RootElement;
        if (!root.TryGetProperty("student", out var student)) throw InvalidResponse();
        var profile = ParseProfile(student, ParseTime(root, "expiresAt"));
        CurrentStudent = profile;
        return profile;
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        if (_token is null) return;
        try
        {
            using var _ = await SendAsync(HttpMethod.Post, "api/v1/student/auth/logout", null, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            ForgetSession();
        }
    }

    public void ForgetSession()
    {
        _token = null;
        CurrentStudent = null;
    }

    public void Dispose()
    {
        ForgetSession();
        _http.Dispose();
    }

    private StudentProfile ApplyAuth(JsonElement root)
    {
        if (!root.TryGetProperty("token", out var tokenElement) ||
            tokenElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(tokenElement.GetString()))
        {
            throw InvalidResponse();
        }

        if (!root.TryGetProperty("student", out var student)) throw InvalidResponse();
        _token = tokenElement.GetString();
        var profile = ParseProfile(student, ParseTime(root, "expiresAt"));
        CurrentStudent = profile;
        return profile;
    }

    private async Task<JsonDocument> SendAsync(
        HttpMethod method,
        string relativePath,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, relativePath);
        if (_token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        }

        if (body is not null) request.Content = JsonContent.Create(body);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CoreApiException("Сервер не ответил вовремя.", inner: exception);
        }
        catch (HttpRequestException exception)
        {
            throw new CoreApiException(
                "Нет связи с сервером. Проверьте подключение к интернету и адрес сервера.", inner: exception);
        }

        using (response)
        {
            string text;
            try
            {
                text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException)
            {
                throw new CoreApiException("Соединение с сервером прервалось.", inner: exception);
            }

            if (!response.IsSuccessStatusCode)
            {
                var code = (string?)null;
                var message = (string?)null;
                try
                {
                    using var error = JsonDocument.Parse(text);
                    if (error.RootElement.TryGetProperty("error", out var details) &&
                        details.ValueKind == JsonValueKind.Object)
                    {
                        if (details.TryGetProperty("code", out var codeElement) &&
                            codeElement.ValueKind == JsonValueKind.String)
                        {
                            code = codeElement.GetString();
                        }

                        if (details.TryGetProperty("message", out var messageElement) &&
                            messageElement.ValueKind == JsonValueKind.String)
                        {
                            message = messageElement.GetString();
                        }
                    }
                }
                catch (JsonException)
                {
                }

                throw new CoreApiException(
                    message ?? $"Ошибка сервера ({(int)response.StatusCode}).", code, response.StatusCode);
            }

            try
            {
                return JsonDocument.Parse(text);
            }
            catch (JsonException exception)
            {
                throw InvalidResponse(exception);
            }
        }
    }

    private static StudentProfile ParseProfile(JsonElement student, DateTimeOffset? expiresAt)
    {
        if (student.ValueKind != JsonValueKind.Object) throw InvalidResponse();
        var username = ReadString(student, "username") ?? throw InvalidResponse();
        return new StudentProfile(
            ReadString(student, "id") ?? "",
            username,
            ReadString(student, "displayName") ?? username,
            ReadString(student, "status") ?? "active",
            ParseTime(student, "lastLoginAt"),
            expiresAt);
    }

    private static DateTimeOffset? ParseTime(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var milliseconds))
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        if (value.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(value.GetString(), out var parsed))
            return parsed;
        return null;
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static CoreApiException InvalidResponse(Exception? inner = null) =>
        new("Сервер вернул неожиданный ответ.", code: "INVALID_RESPONSE", inner: inner);
}
