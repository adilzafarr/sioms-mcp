
using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Newtonsoft.Json;
using sioms_mcp.Services;
using sioms_mcp.src.Models;

namespace sioms_mcp.Tools
{
    /// <summary>
    /// MCP tools for warehouse management operations
    /// </summary>
    [McpServerToolType]
    public class WarehouseTools
    {
        private readonly ISiomsApiService _siomsApiService;
        private readonly IAuthService _authService;
        private readonly ILogger<WarehouseTools> _logger;

        public WarehouseTools(
            ISiomsApiService siomsApiService,
            IAuthService authService,
            ILogger<WarehouseTools> logger)
        {
            _siomsApiService = siomsApiService;
            _authService = authService;
            _logger = logger;
        }

        [McpServerTool(Name = "get_warehouses", Title = "Get Warehouses")]
        [Description("Get all warehouses with basic information and inventory summaries")]
        public async Task<ToolResult> GetWarehousesAsync(
            [Description("Include inventory summary for each warehouse")] bool includeInventorySummary = true)
        {
            try
            {
                _logger.LogInformation("Getting all warehouses with inventory summary: {IncludeInventorySummary}", includeInventorySummary);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                var response = await _siomsApiService.GetWarehousesAsync();

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to get warehouses: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to retrieve warehouses",
                        response.Message ?? "Failed to retrieve warehouses"
                    );
                }

                var warehouses = response.Data?.ToList() ?? new List<Models.Warehouse>();

                if (warehouses.Count == 0)
                {
                    return new ToolResult("🏢 No warehouses found in the system.");
                }

                var warehouseDetails = new List<object>();

                foreach (var warehouse in warehouses)
                {
                    var basicWarehouse = new
                    {
                        warehouse.WarehouseId,
                        warehouse.Name,
                        warehouse.FullAddress,
                        Location = new
                        {
                            warehouse.Street,
                            warehouse.City,
                            warehouse.State,
                            warehouse.Country
                        }
                    };

                    if (includeInventorySummary)
                    {
                        try
                        {
                            var inventoryResponse = await _siomsApiService.GetWarehouseInventoryAsync(warehouse.WarehouseId);
                            var inventory = inventoryResponse.Success && inventoryResponse.Data != null 
                                ? inventoryResponse.Data.ToList() 
                                : new List<Models.WarehouseInventoryDto>();

                            var lowStockResponse = await _siomsApiService.GetLowStockItemsAsync(warehouse.WarehouseId);
                            var lowStockCount = lowStockResponse.Success && lowStockResponse.Data != null 
                                ? lowStockResponse.Data.Count() 
                                : 0;

                            warehouseDetails.Add(new
                            {
                                basicWarehouse.WarehouseId,
                                basicWarehouse.Name,
                                basicWarehouse.FullAddress,
                                basicWarehouse.Location,
                                InventorySummary = new
                                {
                                    TotalItems = inventory.Count,
                                    TotalValue = inventory.Sum(i => i.TotalValue),
                                    ItemsInStock = inventory.Count(i => i.Quantity > 0),
                                    OutOfStock = inventory.Count(i => i.Quantity == 0),
                                    LowStock = lowStockCount,
                                    AverageStockLevel = inventory.Count > 0 ? inventory.Average(i => i.Quantity) : 0
                                },
                                Status = DetermineWarehouseStatus(inventory, lowStockCount)
                            });
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to get inventory for warehouse {WarehouseId}", warehouse.WarehouseId);
                            warehouseDetails.Add(new
                            {
                                basicWarehouse.WarehouseId,
                                basicWarehouse.Name,
                                basicWarehouse.FullAddress,
                                basicWarehouse.Location,
                                InventorySummary = "Error loading inventory data",
                                Status = "Unknown"
                            });
                        }
                    }
                    else
                    {
                        warehouseDetails.Add(basicWarehouse);
                    }
                }

                var result = new
                {
                    TotalWarehouses = warehouses.Count,
                    Warehouses = warehouseDetails,
                    Summary = includeInventorySummary ? new
                    {
                        LocationBreakdown = warehouses.GroupBy(w => w.Country).Select(g => new
                        {
                            Country = g.Key,
                            Count = g.Count(),
                            Cities = g.GroupBy(w => w.City).Select(c => new { City = c.Key, Count = c.Count() })
                        }),
                        TotalInventoryValue = warehouseDetails
                            .Where(w => w.GetType().GetProperty("InventorySummary") != null)
                            .Sum(w => {
                                var summary = w.GetType().GetProperty("InventorySummary")?.GetValue(w);
                                return summary?.GetType().GetProperty("TotalValue")?.GetValue(summary) is decimal val ? val : 0m;
                            }),
                        WarehousesNeedingAttention = warehouseDetails.Count(w => 
                            w.GetType().GetProperty("Status")?.GetValue(w)?.ToString() == "Needs Attention")
                    } : null,
                    Timestamp = DateTime.UtcNow
                };

                return new ToolResult(
                    $"# 🏢 Warehouse Network Overview\n\n" +
                    $"**Total Warehouses:** {result.TotalWarehouses}\n" +
                    (includeInventorySummary ?
                      $"**Total Network Value:** ${result.Summary?.TotalInventoryValue:F2}\n" +
                      $"**Warehouses Needing Attention:** {result.Summary?.WarehousesNeedingAttention}\n" : "")
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting warehouses");
                return new ToolResult(
                    $"Error getting warehouses: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "get_warehouse_details", Title = "Get Warehouse Details")]
        [Description("Get comprehensive details for a specific warehouse including full inventory analysis")]
        public async Task<ToolResult> GetWarehouseDetailsAsync(
            [Description("Warehouse ID to get detailed information for")] int warehouseId)
        {
            try
            {
                _logger.LogInformation("Getting detailed information for warehouse {WarehouseId}", warehouseId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                // Get basic warehouse information
                var warehouseResponse = await _siomsApiService.GetWarehouseByIdAsync(warehouseId);
                if (!warehouseResponse.Success || warehouseResponse.Data == null)
                {
                    return new ToolResult(
                        $"Warehouse with ID {warehouseId} not found",
                        warehouseResponse.Message ?? "Warehouse not found"
                    );
                }

                var warehouse = warehouseResponse.Data;

                // Get inventory details
                var inventoryResponse = await _siomsApiService.GetWarehouseInventoryAsync(warehouseId);
                var inventory = inventoryResponse.Success && inventoryResponse.Data != null 
                    ? inventoryResponse.Data.ToList() 
                    : new List<Models.WarehouseInventoryDto>();

                // Get low stock items
                var lowStockResponse = await _siomsApiService.GetLowStockItemsAsync(warehouseId);
                var lowStockItems = lowStockResponse.Success && lowStockResponse.Data != null 
                    ? lowStockResponse.Data.ToList() 
                    : new List<Models.WarehouseStock>();

                // Calculate detailed analytics
                var analytics = CalculateWarehouseAnalytics(inventory, lowStockItems);

                var result = new
                {
                    Warehouse = new
                    {
                        warehouse.WarehouseId,
                        warehouse.Name,
                        warehouse.FullAddress,
                        Location = new
                        {
                            warehouse.Street,
                            warehouse.City,
                            warehouse.State,
                            warehouse.Country
                        }
                    },
                    InventoryOverview = new
                    {
                        TotalProducts = inventory.Count,
                        TotalStockUnits = inventory.Sum(i => i.Quantity),
                        TotalInventoryValue = inventory.Sum(i => i.TotalValue),
                        AverageProductValue = inventory.Count > 0 ? inventory.Average(i => i.TotalValue) : 0,
                        AverageStockLevel = inventory.Count > 0 ? inventory.Average(i => i.Quantity) : 0
                    },
                    StockStatus = new
                    {
                        InStock = inventory.Count(i => i.Quantity > 0),
                        OutOfStock = inventory.Count(i => i.Quantity == 0),
                        LowStock = lowStockItems.Count,
                        OverStock = inventory.Count(i => i.Quantity > i.ReorderLevel * 3), // Simple overstocking threshold
                        AdequateStock = inventory.Count(i => i.Quantity > i.ReorderLevel && i.Quantity <= i.ReorderLevel * 3)
                    },
                    TopProducts = new
                    {
                        ByValue = inventory.OrderByDescending(i => i.TotalValue).Take(5).Select(i => new
                        {
                            i.ProductName,
                            i.Sku,
                            i.Quantity,
                            Value = i.TotalValue,
                            i.Price
                        }),
                        ByQuantity = inventory.OrderByDescending(i => i.Quantity).Take(5).Select(i => new
                        {
                            i.ProductName,
                            i.Sku,
                            i.Quantity,
                            Value = i.TotalValue
                        })
                    },
                    CriticalItems = lowStockItems.Take(10).Select(ls => new
                    {
                        ProductId = ls.ProductId,
                        ProductName = ls.Product?.Name ?? "Unknown",
                        Sku = ls.Product?.Sku ?? "Unknown",
                        CurrentStock = ls.Quantity,
                        ReorderLevel = ls.Product?.ReorderLevel ?? 0,
                        Deficit = Math.Max(0, (ls.Product?.ReorderLevel ?? 0) - ls.Quantity),
                        Priority = ls.Quantity == 0 ? "URGENT" : ls.Quantity <= (ls.Product?.ReorderLevel ?? 0) / 2 ? "HIGH" : "MEDIUM"
                    }),
                    Analytics = analytics,
                    Recommendations = GenerateWarehouseRecommendations(inventory, lowStockItems, analytics),
                    Timestamp = DateTime.UtcNow
                };

                var statusEmoji = lowStockItems.Count > 5 ? "🔴" : lowStockItems.Count > 0 ? "🟡" : "🟢";
                var healthScore = CalculateWarehouseHealthScore(inventory, lowStockItems);

                return new ToolResult(
                    $"# {statusEmoji} Warehouse Analysis Report\n\n" +
                    $"**Warehouse:** {warehouse.Name}\n" +
                    $"**Location:** {warehouse.FullAddress}\n" +
                    $"**Health Score:** {healthScore:F1}/100\n" +
                    $"**Total Inventory Value:** ${result.InventoryOverview.TotalInventoryValue:F2}\n" +
                    $"**Products Tracked:** {result.InventoryOverview.TotalProducts}\n" +
                    $"**Critical Items:** {result.CriticalItems.Count()}\n\n" +
                    $"## Key Metrics\n" +
                    $"- **In Stock:** {result.StockStatus.InStock} products\n" +
                    $"- **Out of Stock:** {result.StockStatus.OutOfStock} products\n" +
                    $"- **Low Stock:** {result.StockStatus.LowStock} products\n" +
                    $"- **Adequate Stock:** {result.StockStatus.AdequateStock} products\n\n" +
                    $"## Recommendations\n" +
                    $"{string.Join("\n", result.Recommendations.Take(3).Select((r, i) => $"{i + 1}. {r}"))}"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting warehouse details for warehouse {WarehouseId}", warehouseId);
                return new ToolResult(
                    $"Error getting warehouse details: {ex.Message}",
                    ex.Message
                );
            }
        }

        #region Helper Methods

        /// <summary>
        /// Determines warehouse status based on inventory metrics
        /// </summary>
        private static string DetermineWarehouseStatus(List<Models.WarehouseInventoryDto> inventory, int lowStockCount)
        {
            if (inventory.Count == 0) return "Empty";
            
            var outOfStockPercentage = inventory.Count(i => i.Quantity == 0) / (double)inventory.Count;
            var lowStockPercentage = lowStockCount / (double)inventory.Count;

            return (outOfStockPercentage, lowStockPercentage) switch
            {
                (> 0.3, _) => "Critical",
                (_, > 0.2) => "Needs Attention",
                (> 0.1, > 0.1) => "Monitor",
                _ => "Good"
            };
        }

        /// <summary>
        /// Calculates comprehensive warehouse analytics
        /// </summary>
        private static object CalculateWarehouseAnalytics(List<Models.WarehouseInventoryDto> inventory, List<Models.WarehouseStock> lowStockItems)
        {
            var totalValue = inventory.Sum(i => i.TotalValue);
            var totalUnits = inventory.Sum(i => i.Quantity);

            return new
            {
                InventoryTurnover = "N/A", // Would need historical data
                StockoutRate = inventory.Count > 0 ? (inventory.Count(i => i.Quantity == 0) * 100.0 / inventory.Count) : 0,
                LowStockRate = inventory.Count > 0 ? (lowStockItems.Count * 100.0 / inventory.Count) : 0,
                AverageUnitValue = totalUnits > 0 ? totalValue / totalUnits : 0,
                ProductDiversification = inventory.GroupBy(i => GetPriceCategory(i.Price)).Select(g => new
                {
                    Category = g.Key,
                    Count = g.Count(),
                    Value = g.Sum(i => i.TotalValue)
                }),
                StockDistribution = new
                {
                    ZeroStock = inventory.Count(i => i.Quantity == 0),
                    LowStock = lowStockItems.Count,
                    NormalStock = inventory.Count(i => i.Quantity > i.ReorderLevel && i.Quantity <= i.ReorderLevel * 2),
                    HighStock = inventory.Count(i => i.Quantity > i.ReorderLevel * 2)
                }
            };
        }

        /// <summary>
        /// Generates recommendations for warehouse management
        /// </summary>
        private static List<string> GenerateWarehouseRecommendations(
            List<Models.WarehouseInventoryDto> inventory,
            List<Models.WarehouseStock> lowStockItems,
            object analytics)
        {
            var recommendations = new List<string>();

            if (lowStockItems.Count > 0)
            {
                recommendations.Add($"🔴 **Urgent:** Reorder {lowStockItems.Count} low stock items immediately");
            }

            var outOfStockCount = inventory.Count(i => i.Quantity == 0);
            if (outOfStockCount > 0)
            {
                recommendations.Add($"📦 **Critical:** {outOfStockCount} products are completely out of stock");
            }

            var highValueItems = inventory.Where(i => i.TotalValue > 1000).Count();
            if (highValueItems > 0)
            {
                recommendations.Add($"💰 **Monitor:** {highValueItems} high-value items require close monitoring");
            }

            var overstockItems = inventory.Count(i => i.Quantity > i.ReorderLevel * 3);
            if (overstockItems > 0)
            {
                recommendations.Add($"📈 **Optimize:** {overstockItems} items may be overstocked, consider redistribution");
            }

            if (recommendations.Count == 0)
            {
                recommendations.Add("✅ **Good Status:** Warehouse inventory levels are well maintained");
            }

            return recommendations;
        }

        /// <summary>
        /// Calculates a health score for the warehouse (0-100)
        /// </summary>
        private static double CalculateWarehouseHealthScore(
            List<Models.WarehouseInventoryDto> inventory,
            List<Models.WarehouseStock> lowStockItems)
        {
            if (inventory.Count == 0) return 0;

            var stockoutRate = inventory.Count(i => i.Quantity == 0) / (double)inventory.Count;
            var lowStockRate = lowStockItems.Count / (double)inventory.Count;
            
            // Health score calculation (higher is better)
            var baseScore = 100.0;
            baseScore -= stockoutRate * 50; // Penalize stockouts heavily
            baseScore -= lowStockRate * 30; // Penalize low stock moderately
            
            return Math.Max(0, Math.Min(100, baseScore));
        }

        /// <summary>
        /// Gets price category for a product
        /// </summary>
        private static string GetPriceCategory(decimal price)
        {
            return price switch
            {
                < 10 => "Budget",
                < 50 => "Standard",
                < 200 => "Premium",
                _ => "Enterprise"
            };
        }

        #endregion
    }
}