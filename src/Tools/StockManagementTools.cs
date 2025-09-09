using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using sioms_mcp.Services;
using sioms_mcp.src.Models;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace sioms_mcp.Tools
{
    /// <summary>
    /// MCP tools for stock management operations (add, remove, update stock)
    /// </summary>
    [McpServerToolType]
    
    public class StockManagementTools
    {
        private readonly ISiomsApiService _siomsApiService;
        private readonly IAuthService _authService;
        private readonly ILogger<StockManagementTools> _logger;

        public StockManagementTools(
            ISiomsApiService siomsApiService,
            IAuthService authService,
            ILogger<StockManagementTools> logger)
        {
            _siomsApiService = siomsApiService;
            _authService = authService;
            _logger = logger;
        }

        [McpServerTool(Name = "add_stock", Title = "Add Stock")]
        [Description("Add inventory stock to a warehouse for a specific product")]
        public async Task<ToolResult> AddStockAsync(
            [Description("Warehouse ID where stock will be added")] int warehouseId,
            [Description("Product ID for the stock to add")] int productId,
            [Description("Quantity of stock to add (must be positive)")] int quantity)
        {
            try
            {
                if (quantity <= 0)
                {
                    return new ToolResult(
                        "Quantity must be a positive number",
                        "Quantity must be a positive number"
                    );
                }

                _logger.LogInformation("Adding {Quantity} stock for product {ProductId} to warehouse {WarehouseId}", 
                    quantity, productId, warehouseId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                // Get current stock level before adding
                var currentStockResponse = await _siomsApiService.GetWarehouseStockAsync(warehouseId, productId);
                var currentQuantity = currentStockResponse.Success && currentStockResponse.Data != null 
                    ? currentStockResponse.Data.Quantity 
                    : 0;

                // Add the stock
                var response = await _siomsApiService.AddStockAsync(warehouseId, productId, quantity);

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to add stock: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to add stock",
                        response.Message ?? "Failed to add stock"
                    );
                }

                // Get updated stock level
                var updatedStockResponse = await _siomsApiService.GetWarehouseStockAsync(warehouseId, productId);
                var newQuantity = updatedStockResponse.Success && updatedStockResponse.Data != null 
                    ? updatedStockResponse.Data.Quantity 
                    : currentQuantity + quantity;

                // Get product details for better reporting
                var productResponse = await _siomsApiService.GetProductByIdAsync(productId);
                var productName = productResponse.Success && productResponse.Data != null 
                    ? productResponse.Data.Name 
                    : $"Product ID {productId}";

                var result = new
                {
                    Operation = "ADD_STOCK",
                    WarehouseId = warehouseId,
                    ProductId = productId,
                    ProductName = productName,
                    QuantityAdded = quantity,
                    PreviousQuantity = currentQuantity,
                    NewQuantity = newQuantity,
                    Success = response.Data,
                    Timestamp = DateTime.UtcNow
                };

                return new ToolResult(
                    $"# ✅ Stock Added Successfully\n\n" +
                    $"**Product:** {productName}\n" +
                    $"**Warehouse ID:** {warehouseId}\n" +
                    $"**Quantity Added:** +{quantity} units\n" +
                    $"**Previous Stock:** {currentQuantity} units\n" +
                    $"**New Stock Level:** {newQuantity} units\n" +
                    $"**Net Change:** +{newQuantity - currentQuantity} units"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding stock for product {ProductId} to warehouse {WarehouseId}",
                    productId, warehouseId);
                return new ToolResult(
                    $"Error adding stock: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "remove_stock", Title = "Remove Stock")]
        [Description("Remove inventory stock from a warehouse for a specific product")]
        public async Task<ToolResult> RemoveStockAsync(
            [Description("Warehouse ID where stock will be removed from")] int warehouseId,
            [Description("Product ID for the stock to remove")] int productId,
            [Description("Quantity of stock to remove (must be positive)")] int quantity)
        {
            try
            {
                if (quantity <= 0)
                {
                    return new ToolResult(
                        "Quantity must be a positive number",
                        "Quantity must be a positive number"
                    );
                }

                _logger.LogInformation("Removing {Quantity} stock for product {ProductId} from warehouse {WarehouseId}", 
                    quantity, productId, warehouseId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                // Get current stock level before removing
                var currentStockResponse = await _siomsApiService.GetWarehouseStockAsync(warehouseId, productId);
                
                if (!currentStockResponse.Success || currentStockResponse.Data == null)
                {
                    return new ToolResult(
                        $"Could not find stock record for product {productId} in warehouse {warehouseId}",
                        currentStockResponse.Message ?? "Stock record not found"
                    );
                }

                var currentQuantity = currentStockResponse.Data.Quantity;

                if (currentQuantity < quantity)
                {
                    return new ToolResult(
                        $"Cannot remove {quantity} units. Only {currentQuantity} units available in stock.",
                        $"Insufficient stock: requested {quantity}, available {currentQuantity}"
                    );
                }

                // Remove the stock
                var response = await _siomsApiService.RemoveStockAsync(warehouseId, productId, quantity);

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to remove stock: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to remove stock",
                        response.Message ?? "Failed to remove stock"
                    );
                }

                // Get updated stock level
                var updatedStockResponse = await _siomsApiService.GetWarehouseStockAsync(warehouseId, productId);
                var newQuantity = updatedStockResponse.Success && updatedStockResponse.Data != null 
                    ? updatedStockResponse.Data.Quantity 
                    : currentQuantity - quantity;

                // Get product details for better reporting
                var productResponse = await _siomsApiService.GetProductByIdAsync(productId);
                var product = productResponse.Success && productResponse.Data != null 
                    ? productResponse.Data 
                    : null;

                var productName = product?.Name ?? $"Product ID {productId}";
                var isLowStock = product != null && newQuantity <= product.ReorderLevel;

                var result = new
                {
                    Operation = "REMOVE_STOCK",
                    WarehouseId = warehouseId,
                    ProductId = productId,
                    ProductName = productName,
                    QuantityRemoved = quantity,
                    PreviousQuantity = currentQuantity,
                    NewQuantity = newQuantity,
                    IsLowStock = isLowStock,
                    ReorderLevel = product?.ReorderLevel ?? 0,
                    Success = response.Data,
                    Timestamp = DateTime.UtcNow
                };

                var warningMessage = isLowStock 
                    ? $"\n\n⚠️ **LOW STOCK WARNING:** Stock level ({newQuantity}) is at or below reorder level ({product?.ReorderLevel ?? 0})"
                    : "";

                return new ToolResult(
                    $"# ✅ Stock Removed Successfully\n\n" +
                    $"**Product:** {productName}\n" +
                    $"**Warehouse ID:** {warehouseId}\n" +
                    $"**Quantity Removed:** -{quantity} units\n" +
                    $"**Previous Stock:** {currentQuantity} units\n" +
                    $"**New Stock Level:** {newQuantity} units\n" +
                    $"**Net Change:** -{currentQuantity - newQuantity} units{warningMessage}"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing stock for product {ProductId} from warehouse {WarehouseId}",
                    productId, warehouseId);
                return new ToolResult(
                    $"Error removing stock: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "update_stock", Title = "Update Stock")]
        [Description("Set exact stock quantity for a product in a warehouse")]
        public async Task<ToolResult> UpdateStockAsync(
            [Description("Warehouse ID where stock will be updated")] int warehouseId,
            [Description("Product ID for the stock to update")] int productId,
            [Description("New exact quantity to set (must be non-negative)")] int newQuantity)
        {
            try
            {
                if (newQuantity < 0)
                {
                    return new ToolResult(
                        "Quantity must be non-negative",
                        "Quantity must be non-negative"
                    );
                }

                _logger.LogInformation("Updating stock for product {ProductId} in warehouse {WarehouseId} to {NewQuantity}", 
                    productId, warehouseId, newQuantity);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                // Get current stock level
                var currentStockResponse = await _siomsApiService.GetWarehouseStockAsync(warehouseId, productId);
                var currentQuantity = currentStockResponse.Success && currentStockResponse.Data != null 
                    ? currentStockResponse.Data.Quantity 
                    : 0;

                // Create updated stock object
                var updatedStock = new Models.WarehouseStock
                {
                    WarehouseId = warehouseId,
                    ProductId = productId,
                    Quantity = newQuantity
                };

                // Update the stock
                var response = await _siomsApiService.UpdateWarehouseStockAsync(warehouseId, productId, updatedStock);

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to update stock: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to update stock",
                        response.Message ?? "Failed to update stock"
                    );
                }

                // Get product details for better reporting
                var productResponse = await _siomsApiService.GetProductByIdAsync(productId);
                var product = productResponse.Success && productResponse.Data != null 
                    ? productResponse.Data 
                    : null;

                var productName = product?.Name ?? $"Product ID {productId}";
                var isLowStock = product != null && newQuantity <= product.ReorderLevel;
                var stockChange = newQuantity - currentQuantity;
                var changeDirection = stockChange > 0 ? "increased" : stockChange < 0 ? "decreased" : "unchanged";
                var changeIcon = stockChange > 0 ? "📈" : stockChange < 0 ? "📉" : "📊";

                var result = new
                {
                    Operation = "UPDATE_STOCK",
                    WarehouseId = warehouseId,
                    ProductId = productId,
                    ProductName = productName,
                    PreviousQuantity = currentQuantity,
                    NewQuantity = newQuantity,
                    StockChange = stockChange,
                    ChangeDirection = changeDirection,
                    IsLowStock = isLowStock,
                    ReorderLevel = product?.ReorderLevel ?? 0,
                    Success = response.Success,
                    Timestamp = DateTime.UtcNow
                };

                var warningMessage = isLowStock 
                    ? $"\n\n⚠️ **LOW STOCK WARNING:** Stock level ({newQuantity}) is at or below reorder level ({product?.ReorderLevel ?? 0})"
                    : "";

                var changeText = stockChange != 0 
                    ? $"**Stock Change:** {(stockChange > 0 ? "+" : "")}{stockChange} units ({changeDirection})\n"
                    : "**Stock Change:** No change\n";

                return new ToolResult(
                    $"# {changeIcon} Stock Updated Successfully\n\n" +
                    $"**Product:** {productName}\n" +
                    $"**Warehouse ID:** {warehouseId}\n" +
                    $"**Previous Stock:** {currentQuantity} units\n" +
                    $"**New Stock Level:** {newQuantity} units\n" +
                    $"{changeText}{warningMessage}"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating stock for product {ProductId} in warehouse {WarehouseId}",
                    productId, warehouseId);
                return new ToolResult(
                    $"Error updating stock: {ex.Message}",
                    ex.Message
                );
            }
        }
    }
}