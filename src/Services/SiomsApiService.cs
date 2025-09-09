using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using sioms_mcp.Constants;
using sioms_mcp.Models;

namespace sioms_mcp.Services
{
    /// <summary>
    /// Service for communicating with the SIOMS API
    /// </summary>
    public class SiomsApiService : ISiomsApiService
    {
        private readonly HttpClient _httpClient;
        private readonly ConfigurationService _configService;
        private readonly ILogger<SiomsApiService> _logger;

        public SiomsApiService(
            HttpClient httpClient,
            ConfigurationService configService,
            ILogger<SiomsApiService> logger)
        {
            _httpClient = httpClient;
            _configService = configService;
            _logger = logger;

            // Configure HttpClient
            _httpClient.BaseAddress = new Uri(_configService.BaseUrl);
            _httpClient.Timeout = TimeSpan.FromSeconds(_configService.TimeoutSeconds);
            _httpClient.DefaultRequestHeaders.Accept.Clear();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        #region Authentication Methods

        public async Task<ApiResponse<AuthResponse>> LoginAsync(AuthRequest request)
        {
            try
            {
                _logger.LogInformation("Attempting login for user: {Username}", request.Username);
                _logger.LogDebug("Login endpoint: {BaseUrl}/{Endpoint}", _httpClient.BaseAddress, ApiEndpoints.Auth.Login);
                _logger.LogDebug("HTTP Client timeout: {Timeout} seconds", _httpClient.Timeout.TotalSeconds);

                var json = JsonConvert.SerializeObject(request);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                _logger.LogDebug("Sending POST request to login endpoint...");
                var response = await _httpClient.PostAsync(ApiEndpoints.Auth.Login, content);
                var responseContent = await response.Content.ReadAsStringAsync();

                _logger.LogDebug("Login response status: {StatusCode}", response.StatusCode);

                if (response.IsSuccessStatusCode)
                {
                    var apiResponse = JsonConvert.DeserializeObject<ApiResponse<AuthResponse>>(responseContent);
                    return apiResponse ?? new ApiResponse<AuthResponse> { Success = false, Message = "Invalid response format" };
                }
                else
                {
                    var errorResponse = JsonConvert.DeserializeObject<ApiResponse<AuthResponse>>(responseContent);
                    return errorResponse ?? new ApiResponse<AuthResponse> 
                    { 
                        Success = false, 
                        Message = $"HTTP {response.StatusCode}: {response.ReasonPhrase}" 
                    };
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "HTTP error during login - this usually means the SIOMS API server is not running or unreachable");
                _logger.LogError("Check if SIOMS API is running on: {BaseUrl}", _httpClient.BaseAddress);
                return new ApiResponse<AuthResponse>
                {
                    Success = false,
                    Message = $"Failed to authenticate with SIOMS API"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during login");
                return new ApiResponse<AuthResponse>
                {
                    Success = false,
                    Message = $"Failed to authenticate with SIOMS API"
                };
            }
        }

        public async Task<bool> ValidateTokenAsync(string token)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, ApiEndpoints.Auth.Validate);
                // Note: AuthHandler will automatically add the current token,
                // but for validation we need to explicitly use the provided token
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var response = await _httpClient.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating token");
                return false;
            }
        }

        public async Task<ApiResponse<AuthResponse>> RefreshTokenAsync(string token)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, ApiEndpoints.Auth.Refresh);
                // Note: AuthHandler will automatically add the current token,
                // but for refresh we need to explicitly use the provided token
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var response = await _httpClient.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    var apiResponse = JsonConvert.DeserializeObject<ApiResponse<AuthResponse>>(responseContent);
                    return apiResponse ?? new ApiResponse<AuthResponse> { Success = false, Message = "Invalid response format" };
                }
                else
                {
                    return new ApiResponse<AuthResponse>
                    {
                        Success = false,
                        Message = $"HTTP {response.StatusCode}: {response.ReasonPhrase}"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing token");
                return new ApiResponse<AuthResponse>
                {
                    Success = false,
                    Message = $"Error refreshing token: {ex.Message}"
                };
            }
        }

        #endregion

        #region Product Methods

        public async Task<ApiResponse<IEnumerable<Product>>> GetProductsAsync()
        {
            return await GetAsync<IEnumerable<Product>>(ApiEndpoints.Product.Base);
        }

        public async Task<ApiResponse<Product>> GetProductByIdAsync(int productId)
        {
            return await GetAsync<Product>(ApiEndpoints.Product.ById(productId));
        }

        public async Task<ApiResponse<Product>> CreateProductAsync(Product product)
        {
            return await PostAsync<Product>(ApiEndpoints.Product.Base, product);
        }

        #endregion

        #region Warehouse Methods

        public async Task<ApiResponse<IEnumerable<Warehouse>>> GetWarehousesAsync()
        {
            return await GetAsync<IEnumerable<Warehouse>>(ApiEndpoints.Warehouse.Base);
        }

        public async Task<ApiResponse<Warehouse>> GetWarehouseByIdAsync(int warehouseId)
        {
            return await GetAsync<Warehouse>(ApiEndpoints.Warehouse.ById(warehouseId));
        }

        #endregion

        #region Inventory Methods

        public async Task<ApiResponse<IEnumerable<WarehouseInventoryDto>>> GetWarehouseInventoryAsync(int warehouseId)
        {
            return await GetAsync<IEnumerable<WarehouseInventoryDto>>(ApiEndpoints.Warehouse.Inventory(warehouseId));
        }

        public async Task<ApiResponse<IEnumerable<WarehouseInventoryDto>>> GetAllWarehousesInventoryAsync()
        {
            return await GetAsync<IEnumerable<WarehouseInventoryDto>>(ApiEndpoints.Warehouse.AllInventory);
        }

        public async Task<ApiResponse<IEnumerable<WarehouseStock>>> GetLowStockItemsAsync(int warehouseId)
        {
            return await GetAsync<IEnumerable<WarehouseStock>>(ApiEndpoints.Warehouse.LowStock(warehouseId));
        }

        #endregion

        #region Stock Methods

        public async Task<ApiResponse<WarehouseStock>> GetWarehouseStockAsync(int warehouseId, int productId)
        {
            return await GetAsync<WarehouseStock>(ApiEndpoints.Warehouse.Stock(warehouseId, productId));
        }

        public async Task<ApiResponse<WarehouseStock>> UpdateWarehouseStockAsync(int warehouseId, int productId, WarehouseStock stock)
        {
            return await PutAsync<WarehouseStock>(ApiEndpoints.Warehouse.Stock(warehouseId, productId), stock);
        }

        public async Task<ApiResponse<bool>> AddStockAsync(int warehouseId, int productId, int quantity)
        {
            var request = new QuantityRequest { Quantity = quantity };
            return await PostAsync<bool>(ApiEndpoints.Warehouse.AddStock(warehouseId, productId), request);
        }

        public async Task<ApiResponse<bool>> RemoveStockAsync(int warehouseId, int productId, int quantity)
        {
            var request = new QuantityRequest { Quantity = quantity };
            return await PostAsync<bool>(ApiEndpoints.Warehouse.RemoveStock(warehouseId, productId), request);
        }

        public async Task<ApiResponse<int>> GetTotalStockForProductAsync(int productId)
        {
            return await GetAsync<int>(ApiEndpoints.Warehouse.TotalStock(productId));
        }

        #endregion

        #region Helper Methods

        private async Task<ApiResponse<T>> GetAsync<T>(string endpoint)
        {
            return await SendRequestAsync<T>(HttpMethod.Get, endpoint);
        }

        private async Task<ApiResponse<T>> PostAsync<T>(string endpoint, object data)
        {
            return await SendRequestAsync<T>(HttpMethod.Post, endpoint, data);
        }

        private async Task<ApiResponse<T>> PutAsync<T>(string endpoint, object data)
        {
            return await SendRequestAsync<T>(HttpMethod.Put, endpoint, data);
        }

        private async Task<ApiResponse<T>> SendRequestAsync<T>(HttpMethod method, string endpoint, object? data = null)
        {
            try
            {
                using var request = new HttpRequestMessage(method, endpoint);

                if (data != null)
                {
                    var json = JsonConvert.SerializeObject(data);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                }

                var response = await _httpClient.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                _logger.LogDebug("API call: {Method} {Endpoint} - Status: {StatusCode}", 
                    method, endpoint, response.StatusCode);

                if (response.IsSuccessStatusCode)
                {
                    var apiResponse = JsonConvert.DeserializeObject<ApiResponse<T>>(responseContent);
                    return apiResponse ?? new ApiResponse<T> 
                    { 
                        Success = false, 
                        Message = "Invalid response format" 
                    };
                }
                else
                {
                    _logger.LogWarning("API error: {Method} {Endpoint} - {StatusCode}: {Content}", 
                        method, endpoint, response.StatusCode, responseContent);
                    
                    var errorResponse = JsonConvert.DeserializeObject<ApiResponse<T>>(responseContent);
                    return errorResponse ?? new ApiResponse<T> 
                    { 
                        Success = false, 
                        Message = $"HTTP {response.StatusCode}: {response.ReasonPhrase}" 
                    };
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "HTTP error calling {Method} {Endpoint}", method, endpoint);
                return new ApiResponse<T> 
                { 
                    Success = false, 
                    Message = $"Network error: {ex.Message}" 
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error calling {Method} {Endpoint}", method, endpoint);
                return new ApiResponse<T> 
                { 
                    Success = false, 
                    Message = $"Unexpected error: {ex.Message}" 
                };
            }
        }

        #endregion
    }
}