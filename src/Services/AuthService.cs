using System.IdentityModel.Tokens.Jwt;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using sioms_mcp.Constants;
using sioms_mcp.Models;

namespace sioms_mcp.Services
{
    /// <summary>
    /// Authentication service for managing JWT tokens
    /// </summary>
    public class AuthService : IAuthService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ConfigurationService _configService;
        private readonly ILogger<AuthService> _logger;

        private AuthResponse? _currentUser;
        private string? _currentToken;
        private DateTime _tokenExpiry = DateTime.MinValue;
        private readonly SemaphoreSlim _authSemaphore = new(1, 1);

        public AuthService(
            IHttpClientFactory httpClientFactory,
            ConfigurationService configService,
            ILogger<AuthService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configService = configService;
            _logger = logger;
        }

        public bool IsAuthenticated => 
            !string.IsNullOrEmpty(_currentToken) && 
            DateTime.UtcNow < _tokenExpiry.AddMinutes(-5); // 5 minute buffer

        public AuthResponse? CurrentUser => _currentUser;

        public async Task<string> GetValidTokenAsync()
        {
            await _authSemaphore.WaitAsync();
            try
            {
                // Check if we have a valid token
                if (IsAuthenticated && !string.IsNullOrEmpty(_currentToken))
                {
                    _logger.LogDebug("Using existing valid token");
                    return _currentToken;
                }

                // Try to refresh token if we have one
                if (!string.IsNullOrEmpty(_currentToken) && await RefreshTokenAsync())
                {
                    _logger.LogInformation("Token refreshed successfully");
                    return _currentToken!;
                }

                // Login with credentials
                if (await LoginAsync(_configService.Username, _configService.Password))
                {
                    _logger.LogInformation("Logged in successfully");
                    return _currentToken!;
                }

                throw new UnauthorizedAccessException("Failed to authenticate with SIOMS API");
            }
            finally
            {
                _authSemaphore.Release();
            }
        }

        public async Task<bool> LoginAsync(string username, string password)
        {
            try
            {
                _logger.LogInformation("Attempting login for user: {Username}", username);
                _logger.LogDebug("API Base URL: {BaseUrl}", _configService.BaseUrl);

                var loginRequest = new AuthRequest
                {
                    Username = username,
                    Password = password
                };

                using var client = _httpClientFactory.CreateClient("SiomsAuthClient");

                var json = JsonConvert.SerializeObject(loginRequest);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");

                _logger.LogDebug("Sending login request to SIOMS API...");
                var response = await client.PostAsync(ApiEndpoints.Auth.Login, content);
                var responseData = await response.Content.ReadAsStringAsync();
                _logger.LogDebug("Login API response received - Status: {StatusCode}", response.StatusCode);

                if (response.IsSuccessStatusCode)
                {
                    var apiResponse = JsonConvert.DeserializeObject<ApiResponse<AuthResponse>>(responseData)
                                      ?? new ApiResponse<AuthResponse> { Success = false, Message = "Invalid response format" };

                    if (apiResponse.Success && apiResponse.Data != null)
                    {
                        _currentUser = apiResponse.Data;
                        _currentToken = apiResponse.Data.Token;
                        _tokenExpiry = apiResponse.Data.ExpiresAt;

                        _logger.LogInformation("Login successful for user: {Username}, expires at: {ExpiresAt}",
                            username, _tokenExpiry);

                        return true;
                    }

                    _logger.LogWarning("Login failed for user: {Username} - {Message}", username, apiResponse.Message);
                    return false;
                }
                else
                {
                    _logger.LogWarning("Login failed for user: {Username} - HTTP {StatusCode}", username, response.StatusCode);
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login for user: {Username}", username);
                return false;
            }
        }

        public async Task<bool> ValidateTokenAsync(string token)
        {
            try
            {
                if (string.IsNullOrEmpty(token))
                    return false;

                // Basic JWT token structure validation
                var handler = new JwtSecurityTokenHandler();
                if (!handler.CanReadToken(token))
                    return false;

                var jwtToken = handler.ReadJwtToken(token);

                // Check expiration
                if (jwtToken.ValidTo <= DateTime.UtcNow)
                {
                    _logger.LogDebug("Token has expired");
                    return false;
                }

                using var client = _httpClientFactory.CreateClient("SiomsAuthClient");
                using var request = new HttpRequestMessage(HttpMethod.Get, ApiEndpoints.Auth.Validate);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var response = await client.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating token");
                return false;
            }
        }

        public async Task<bool> RefreshTokenAsync()
        {
            try
            {
                if (string.IsNullOrEmpty(_currentToken))
                {
                    _logger.LogDebug("No current token to refresh");
                    return false;
                }

                _logger.LogInformation("Attempting to refresh token");

                using var client = _httpClientFactory.CreateClient("SiomsAuthClient");
                using var request = new HttpRequestMessage(HttpMethod.Post, ApiEndpoints.Auth.Refresh);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _currentToken);

                var response = await client.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    var apiResponse = JsonConvert.DeserializeObject<ApiResponse<AuthResponse>>(responseContent);
                    if (apiResponse != null && apiResponse.Success && apiResponse.Data != null)
                    {
                        _currentUser = apiResponse.Data;
                        _currentToken = apiResponse.Data.Token;
                        _tokenExpiry = apiResponse.Data.ExpiresAt;

                        _logger.LogInformation("Token refreshed successfully, expires at: {ExpiresAt}", _tokenExpiry);
                        return true;
                    }
                }

                _logger.LogWarning("Token refresh failed: HTTP {StatusCode}", response.StatusCode);

                // Clear invalid token
                _currentToken = null;
                _currentUser = null;
                _tokenExpiry = DateTime.MinValue;

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing token");
                return false;
            }
        }

        public void Dispose()
        {
            _authSemaphore?.Dispose();
        }
    }
}