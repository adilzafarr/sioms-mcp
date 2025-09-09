using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using sioms_mcp.Services;
using sioms_mcp.src.Models;
using ModelContextProtocol.Protocol;

namespace sioms_mcp.Tools
{
    /// <summary>
    /// MCP tools for inventory management operations
    /// </summary>
    [McpServerToolType]
    public class InventoryTools
    {
        private readonly ISiomsApiService _siomsApiService;
        private readonly IAuthService _authService;
        private readonly ILogger<InventoryTools> _logger;

        public InventoryTools(
            ISiomsApiService siomsApiService,
            IAuthService authService,
            ILogger<InventoryTools> logger)
        {
            _siomsApiService = siomsApiService;
            _authService = authService;
            _logger = logger;
        }

        [McpServerTool(Name = "check_warehouse_inventory", Title = "Check Warehouse Inventory")]
        [Description("Get complete inventory for a specific warehouse with detailed product information")]
        public async Task<ToolResult> CheckWarehouseInventoryAsync(
            [Description("Warehouse ID to check inventory for")] int warehouseId,
            [Description("Include detailed product information in the response")] bool includeDetails = true)
        {
            try
            {
                _logger.LogInformation("Checking inventory for warehouse {WarehouseId}", warehouseId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                var response = await _siomsApiService.GetWarehouseInventoryAsync(warehouseId);

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to get warehouse inventory: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to retrieve warehouse inventory",
                        response.Message ?? "Failed to retrieve warehouse inventory"
                    );
                }

                var inventory = response.Data?.ToList() ?? new List<Models.WarehouseInventoryDto>();
                
                var result = new
                {
                    WarehouseId = warehouseId,
                    TotalItems = inventory.Count,
                    TotalValue = inventory.Sum(i => i.TotalValue),
                    LowStockItems = inventory.Count(i => i.IsLowStock),
                    Inventory = includeDetails ? inventory.Cast<object>() : inventory.Select(i => new
                    {
                        i.ProductName,
                        i.Sku,
                        i.Quantity,
                        i.IsLowStock
                    }).Cast<object>(),
                    Summary = new
                    {
                        InStock = inventory.Count(i => i.Quantity > 0),
                        OutOfStock = inventory.Count(i => i.Quantity == 0),
                        NeedsReorder = inventory.Count(i => i.IsLowStock)
                    },
                    Timestamp = DateTime.UtcNow
                };

                return new ToolResult(
                    $"# Warehouse {warehouseId} Inventory Report\n\n" +
                    $"**Total Items:** {result.TotalItems}\n" +
                    $"**Total Inventory Value:** ${result.TotalValue:F2}\n" +
                    $"**Low Stock Items:** {result.LowStockItems}\n\n" +
                    $"## Summary\n" +
                    $"- Items in Stock: {result.Summary.InStock}\n" +
                    $"- Out of Stock: {result.Summary.OutOfStock}\n" +
                    $"- Need Reorder: {result.Summary.NeedsReorder}"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking warehouse inventory for warehouse {WarehouseId}", warehouseId);
                return new ToolResult(
                    $"Error checking inventory: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "check_product_stock", Title = "Check Product Stock")]
        [Description("Check stock levels for a specific product across all warehouses")]
        public async Task<ToolResult> CheckProductStockAsync(
            [Description("Product ID to check stock levels for")] int productId)
        {
            try
            {
                _logger.LogInformation("Checking stock levels for product {ProductId}", productId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                // Get product details
                var productResponse = await _siomsApiService.GetProductByIdAsync(productId);
                if (!productResponse.Success || productResponse.Data == null)
                {
                    return new ToolResult(
                        $"Product with ID {productId} not found",
                        productResponse.Message ?? "Product not found"
                    );
                }

                var product = productResponse.Data;

                // Get total stock across all warehouses
                var totalStockResponse = await _siomsApiService.GetTotalStockForProductAsync(productId);
                if (!totalStockResponse.Success)
                {
                    return new ToolResult(
                        $"Failed to get total stock: {totalStockResponse.Message}",
                        totalStockResponse.Message ?? "Failed to get total stock"
                    );
                }

                var totalStock = totalStockResponse.Data;

                // Get all warehouses inventory to see breakdown by warehouse
                var allInventoryResponse = await _siomsApiService.GetAllWarehousesInventoryAsync();
                var warehouseBreakdown = allInventoryResponse.Success && allInventoryResponse.Data != null
                    ? allInventoryResponse.Data.Where(i => i.ProductId == productId).ToList()
                    : new List<Models.WarehouseInventoryDto>();

                var result = new
                {
                    Product = new
                    {
                        product.ProductId,
                        product.Name,
                        product.Sku,
                        product.Price,
                        product.ReorderLevel
                    },
                    TotalStock = totalStock,
                    StockStatus = totalStock <= product.ReorderLevel ? "LOW STOCK" : "OK",
                    NeedsReorder = totalStock <= product.ReorderLevel,
                    WarehouseBreakdown = warehouseBreakdown.Select(w => new
                    {
                        w.WarehouseId,
                        w.WarehouseName,
                        w.Quantity,
                        Status = w.Quantity <= product.ReorderLevel ? "Low" : "OK"
                    }),
                    Timestamp = DateTime.UtcNow
                };

                var statusEmoji = result.NeedsReorder ? "🔴" : "🟢";
                
                return new ToolResult(
                    $"# {statusEmoji} Product Stock Report\n\n" +
                    $"**Product:** {product.Name} (SKU: {product.Sku})\n" +
                    $"**Total Stock:** {totalStock} units\n" +
                    $"**Reorder Level:** {product.ReorderLevel} units\n" +
                    $"**Status:** {result.StockStatus}\n" +
                    $"**Price:** ${product.Price:F2}"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking product stock for product {ProductId}", productId);
                return new ToolResult(
                    $"Error checking product stock: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "get_low_stock_items", Title = "Get Low Stock Items")]
        [Description("Find products below reorder levels in a specific warehouse")]
        public async Task<ToolResult> GetLowStockItemsAsync(
            [Description("Warehouse ID to check for low stock items")] int warehouseId)
        {
            try
            {
                _logger.LogInformation("Getting low stock items for warehouse {WarehouseId}", warehouseId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                var response = await _siomsApiService.GetLowStockItemsAsync(warehouseId);

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to get low stock items: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to retrieve low stock items",
                        response.Message ?? "Failed to retrieve low stock items"
                    );
                }

                var lowStockItems = response.Data?.ToList() ?? new List<Models.WarehouseStock>();

                if (lowStockItems.Count == 0)
                {
                    return new ToolResult($"🟢 **Great News!** No low stock items found in warehouse {warehouseId}.");
                }

                var result = new
                {
                    WarehouseId = warehouseId,
                    LowStockCount = lowStockItems.Count,
                    Items = lowStockItems.Select(item => new
                    {
                        ProductId = item.ProductId,
                        ProductName = item.Product?.Name ?? "Unknown",
                        Sku = item.Product?.Sku ?? "Unknown",
                        CurrentStock = item.Quantity,
                        ReorderLevel = item.Product?.ReorderLevel ?? 0,
                        StockDeficit = Math.Max(0, (item.Product?.ReorderLevel ?? 0) - item.Quantity),
                        SuggestedOrderQuantity = Math.Max(50, (item.Product?.ReorderLevel ?? 0) * 2 - item.Quantity)
                    }),
                    TotalEstimatedCost = lowStockItems
                        .Where(i => i.Product != null)
                        .Sum(i => (Math.Max(50, i.Product.ReorderLevel * 2 - i.Quantity)) * i.Product.Price),
                    Timestamp = DateTime.UtcNow
                };

                return new ToolResult(
                    $"# 🔴 Low Stock Alert - Warehouse {warehouseId}\n\n" +
                    $"**Items Below Reorder Level:** {result.LowStockCount}\n" +
                    $"**Estimated Restock Cost:** ${result.TotalEstimatedCost:F2}\n\n" +
                    $"*Suggested order quantities are calculated as: max(50, reorder_level × 2 - current_stock)*"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting low stock items for warehouse {WarehouseId}", warehouseId);
                return new ToolResult(
                    $"Error getting low stock items: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "get_total_stock", Title = "Get Total Stock")]
        [Description("Get total stock for a specific product across all warehouses")]
        public async Task<ToolResult> GetTotalStockAsync(
            [Description("Product ID to get total stock for")] int productId)
        {
            try
            {
                _logger.LogInformation("Getting total stock for product {ProductId}", productId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                // Get product details
                var productResponse = await _siomsApiService.GetProductByIdAsync(productId);
                if (!productResponse.Success || productResponse.Data == null)
                {
                    return new ToolResult(
                        $"Product with ID {productId} not found",
                        productResponse.Message ?? "Product not found"
                    );
                }

                var product = productResponse.Data;

                // Get total stock
                var totalStockResponse = await _siomsApiService.GetTotalStockForProductAsync(productId);
                if (!totalStockResponse.Success)
                {
                    return new ToolResult(
                        $"Failed to get total stock: {totalStockResponse.Message}",
                        totalStockResponse.Message ?? "Failed to get total stock"
                    );
                }

                var totalStock = totalStockResponse.Data;
                var stockStatus = totalStock <= product.ReorderLevel ? "CRITICAL - REORDER NEEDED" : 
                                 totalStock <= product.ReorderLevel * 2 ? "LOW - MONITOR CLOSELY" : "ADEQUATE";

                var result = new
                {
                    Product = new
                    {
                        product.ProductId,
                        product.Name,
                        product.Sku,
                        product.Price,
                        product.ReorderLevel
                    },
                    TotalStock = totalStock,
                    StockStatus = stockStatus,
                    TotalValue = totalStock * product.Price,
                    DaysUntilReorder = totalStock <= product.ReorderLevel ? 0 : 
                        Math.Max(0, (totalStock - product.ReorderLevel)), // Simplified calculation
                    Timestamp = DateTime.UtcNow
                };

                var statusEmoji = totalStock <= product.ReorderLevel ? "🔴" : 
                                 totalStock <= product.ReorderLevel * 2 ? "🟡" : "🟢";

                return new ToolResult(
                    $"# {statusEmoji} Total Stock Summary\n\n" +
                    $"**Product:** {product.Name} (SKU: {product.Sku})\n" +
                    $"**Total Stock:** {totalStock} units\n" +
                    $"**Stock Status:** {stockStatus}\n" +
                    $"**Total Inventory Value:** ${result.TotalValue:F2}\n" +
                    $"**Reorder Level:** {product.ReorderLevel} units\n" +
                    $"**Unit Price:** ${product.Price:F2}"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting total stock for product {ProductId}", productId);
                return new ToolResult(
                    $"Error getting total stock: {ex.Message}",
                    ex.Message
                );
            }
        }
    }
}