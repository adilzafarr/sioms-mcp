using sioms_mcp.Models;

namespace sioms_mcp.Services
{
    /// <summary>
    /// Interface for SIOMS API service
    /// </summary>
    public interface ISiomsApiService
    {
        // Authentication methods
        Task<ApiResponse<AuthResponse>> LoginAsync(AuthRequest request);
        Task<bool> ValidateTokenAsync(string token);
        Task<ApiResponse<AuthResponse>> RefreshTokenAsync(string token);

        // Product methods
        Task<ApiResponse<IEnumerable<Product>>> GetProductsAsync();
        Task<ApiResponse<Product>> GetProductByIdAsync(int productId);
        Task<ApiResponse<Product>> CreateProductAsync(Product product);

        // Warehouse methods
        Task<ApiResponse<IEnumerable<Warehouse>>> GetWarehousesAsync();
        Task<ApiResponse<Warehouse>> GetWarehouseByIdAsync(int warehouseId);

        // Inventory methods
        Task<ApiResponse<IEnumerable<WarehouseInventoryDto>>> GetWarehouseInventoryAsync(int warehouseId);
        Task<ApiResponse<IEnumerable<WarehouseInventoryDto>>> GetAllWarehousesInventoryAsync();
        Task<ApiResponse<IEnumerable<WarehouseStock>>> GetLowStockItemsAsync(int warehouseId);

        // Stock methods
        Task<ApiResponse<WarehouseStock>> GetWarehouseStockAsync(int warehouseId, int productId);
        Task<ApiResponse<WarehouseStock>> UpdateWarehouseStockAsync(int warehouseId, int productId, WarehouseStock stock);
        Task<ApiResponse<bool>> AddStockAsync(int warehouseId, int productId, int quantity);
        Task<ApiResponse<bool>> RemoveStockAsync(int warehouseId, int productId, int quantity);
        Task<ApiResponse<int>> GetTotalStockForProductAsync(int productId);
    }
}