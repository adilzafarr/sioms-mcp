using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using sioms_mcp.Services;
using sioms_mcp.Models;
using sioms_mcp.src.Models;

namespace sioms_mcp.Tools
{
    /// <summary>
    /// MCP tools for product management operations
    /// </summary>
    [McpServerToolType]
    public class ProductTools
    {
        private readonly ISiomsApiService _siomsApiService;
        private readonly IAuthService _authService;
        private readonly ILogger<ProductTools> _logger;

        public ProductTools(
            ISiomsApiService siomsApiService,
            IAuthService authService,
            ILogger<ProductTools> logger)
        {
            _siomsApiService = siomsApiService;
            _authService = authService;
            _logger = logger;
        }

        [McpServerTool(Name = "get_products", Title = "Get Products")]
        [Description("Get all products with optional filtering and detailed information")]
        public async Task<ToolResult> GetProductsAsync(
            [Description("Include detailed stock information across all warehouses")] bool includeStockInfo = false)
        {
            try
            {
                _logger.LogInformation("Getting all products with stock info: {IncludeStockInfo}", includeStockInfo);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                var response = await _siomsApiService.GetProductsAsync();

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to get products: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to retrieve products",
                        response.Message ?? "Failed to retrieve products"
                    );
                }

                var products = response.Data?.ToList() ?? new List<Product>();

                if (products.Count == 0)
                {
                    return new ToolResult("📦 No products found in the system.");
                }

                var result = new
                {
                    TotalProducts = products.Count,
                    Products = products.Select(p => new
                    {
                        p.ProductId,
                        p.Name,
                        p.Sku,
                        p.Price,
                        p.ReorderLevel,
                        Category = GetProductCategory(p.Price), // Simple categorization
                        Value = "Medium" // Placeholder for product value assessment
                    }),
                    Summary = new
                    {
                        AveragePrice = products.Average(p => p.Price),
                        MaxPrice = products.Max(p => p.Price),
                        MinPrice = products.Min(p => p.Price),
                        TotalCatalogValue = products.Sum(p => p.Price),
                        AverageReorderLevel = products.Average(p => p.ReorderLevel)
                    },
                    Timestamp = DateTime.UtcNow
                };

                // If stock info is requested, get stock levels for each product
                object finalResult = result;
                
                if (includeStockInfo)
                {
                    _logger.LogInformation("Fetching stock information for all products");
                    
                    var productsWithStock = new List<object>();
                    
                    foreach (var product in products)
                    {
                        try
                        {
                            var stockResponse = await _siomsApiService.GetTotalStockForProductAsync(product.ProductId);
                            var totalStock = stockResponse.Success ? stockResponse.Data : 0;
                            
                            productsWithStock.Add(new
                            {
                                product.ProductId,
                                product.Name,
                                product.Sku,
                                product.Price,
                                product.ReorderLevel,
                                TotalStock = totalStock,
                                StockValue = totalStock * product.Price,
                                StockStatus = totalStock <= product.ReorderLevel ? "Low Stock" : 
                                             totalStock <= product.ReorderLevel * 2 ? "Monitor" : "Adequate",
                                Category = GetProductCategory(product.Price)
                            });
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to get stock for product {ProductId}", product.ProductId);
                            productsWithStock.Add(new
                            {
                                product.ProductId,
                                product.Name,
                                product.Sku,
                                product.Price,
                                product.ReorderLevel,
                                TotalStock = "Error",
                                StockValue = "N/A",
                                StockStatus = "Unknown",
                                Category = GetProductCategory(product.Price)
                            });
                        }
                    }

                    finalResult = new
                    {
                        result.TotalProducts,
                        Products = productsWithStock,
                        result.Summary,
                        StockSummary = new
                        {
                            ProductsInStock = productsWithStock.Count(p => p.GetType().GetProperty("TotalStock")?.GetValue(p) is int stock && stock > 0),
                            LowStockProducts = productsWithStock.Count(p => p.GetType().GetProperty("StockStatus")?.GetValue(p)?.ToString() == "Low Stock"),
                            TotalInventoryValue = productsWithStock
                                .Where(p => p.GetType().GetProperty("StockValue") != null)
                                .Sum(p => p.GetType().GetProperty("StockValue")?.GetValue(p) is decimal val ? val : 0m)
                        },
                        result.Timestamp
                    };
                }

                return new ToolResult(
                    $"# 📦 Product Catalog Report\n\n" +
                    $"**Total Products:** {result.TotalProducts}\n" +
                    $"**Price Range:** ${result.Summary.MinPrice:F2} - ${result.Summary.MaxPrice:F2}\n" +
                    $"**Average Price:** ${result.Summary.AveragePrice:F2}\n" +
                    $"**Total Catalog Value:** ${result.Summary.TotalCatalogValue:F2}\n\n" +
                    (includeStockInfo ? "## Products with Stock Information" : "## Product List")
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting products");
                return new ToolResult(
                    $"Error getting products: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "get_product_details", Title = "Get Product Details")]
        [Description("Get detailed information for a specific product including stock levels")]
        public async Task<ToolResult> GetProductDetailsAsync(
            [Description("Product ID to get details for")] int productId)
        {
            try
            {
                _logger.LogInformation("Getting details for product {ProductId}", productId);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                var response = await _siomsApiService.GetProductByIdAsync(productId);

                if (!response.Success || response.Data == null)
                {
                    return new ToolResult(
                        $"Product with ID {productId} not found",
                        response.Message ?? "Product not found"
                    );
                }

                var product = response.Data;

                // Get total stock across all warehouses
                var totalStockResponse = await _siomsApiService.GetTotalStockForProductAsync(productId);
                var totalStock = totalStockResponse.Success ? totalStockResponse.Data : 0;

                // Get warehouse-specific stock levels
                var inventoryResponse = await _siomsApiService.GetAllWarehousesInventoryAsync();
                var warehouseStocks = inventoryResponse.Success && inventoryResponse.Data != null
                    ? inventoryResponse.Data.Where(i => i.ProductId == productId).ToList()
                    : new List<WarehouseInventoryDto>();

                var result = new
                {
                    Product = new
                    {
                        product.ProductId,
                        product.Name,
                        product.Sku,
                        product.Price,
                        product.ReorderLevel,
                        Category = GetProductCategory(product.Price),
                        PriceCategory = product.Price < 10 ? "Budget" : product.Price < 50 ? "Standard" : "Premium"
                    },
                    StockInformation = new
                    {
                        TotalStock = totalStock,
                        TotalValue = totalStock * product.Price,
                        StockStatus = totalStock <= product.ReorderLevel ? "CRITICAL - REORDER NEEDED" : 
                                     totalStock <= product.ReorderLevel * 2 ? "LOW - MONITOR CLOSELY" : "ADEQUATE",
                        IsLowStock = totalStock <= product.ReorderLevel,
                        StockDeficit = Math.Max(0, product.ReorderLevel - totalStock),
                        RecommendedOrderQuantity = totalStock <= product.ReorderLevel 
                            ? Math.Max(50, product.ReorderLevel * 3 - totalStock) 
                            : 0
                    },
                    WarehouseBreakdown = warehouseStocks.Select(ws => new
                    {
                        ws.WarehouseId,
                        ws.WarehouseName,
                        ws.Quantity,
                        Value = ws.Quantity * product.Price,
                        Status = ws.Quantity <= product.ReorderLevel ? "Low" : "OK",
                        PercentOfTotal = totalStock > 0 ? (ws.Quantity * 100.0 / totalStock) : 0
                    }),
                    Analytics = new
                    {
                        WarehousesWithStock = warehouseStocks.Count(ws => ws.Quantity > 0),
                        WarehousesOutOfStock = warehouseStocks.Count(ws => ws.Quantity == 0),
                        LargestStockWarehouse = warehouseStocks.OrderByDescending(ws => ws.Quantity).FirstOrDefault()?.WarehouseName ?? "None",
                        DistributionScore = CalculateDistributionScore(warehouseStocks)
                    },
                    Timestamp = DateTime.UtcNow
                };

                var statusEmoji = result.StockInformation.IsLowStock ? "🔴" : 
                                 totalStock <= product.ReorderLevel * 2 ? "🟡" : "🟢";

                var recommendations = new List<string>();
                if (result.StockInformation.IsLowStock)
                {
                    recommendations.Add($"⚠️ **Immediate Action Required:** Order {result.StockInformation.RecommendedOrderQuantity} units");
                }
                if (result.Analytics.WarehousesOutOfStock > 0)
                {
                    recommendations.Add($"📦 **Distribution Issue:** {result.Analytics.WarehousesOutOfStock} warehouse(s) out of stock");
                }
                if (result.Analytics.DistributionScore < 0.5)
                {
                    recommendations.Add("🔄 **Consider Stock Redistribution:** Uneven distribution across warehouses");
                }

                var recommendationText = recommendations.Any() 
                    ? $"\n\n## Recommendations\n{string.Join("\n", recommendations)}\n"
                    : "\n\n✅ **No immediate action required**\n";

                return new ToolResult(
                    $"# {statusEmoji} Product Details Report\n\n" +
                    $"**Product:** {product.Name} (SKU: {product.Sku})\n" +
                    $"**Price:** ${product.Price:F2}\n" +
                    $"**Total Stock:** {totalStock} units\n" +
                    $"**Total Value:** ${result.StockInformation.TotalValue:F2}\n" +
                    $"**Stock Status:** {result.StockInformation.StockStatus}\n" +
                    $"**Reorder Level:** {product.ReorderLevel} units{recommendationText}"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting product details for product {ProductId}", productId);
                return new ToolResult(
                    $"Error getting product details: {ex.Message}",
                    ex.Message
                );
            }
        }

        [McpServerTool(Name = "create_product", Title = "Create Product")]
        [Description("Create a new product in the SIOMS system")]
        public async Task<ToolResult> CreateProductAsync(
            [Description("Product name")] string name,
            [Description("Product SKU (Stock Keeping Unit) - must be unique")] string sku,
            [Description("Product price (must be positive)")] decimal price,
            [Description("Reorder level - minimum stock level before reordering")] int reorderLevel = 10)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    return new ToolResult("Product name is required", "Product name is required");
                }

                if (string.IsNullOrWhiteSpace(sku))
                {
                    return new ToolResult("Product SKU is required", "Product SKU is required");
                }

                if (price <= 0)
                {
                    return new ToolResult("Price must be positive", "Price must be positive");
                }

                if (reorderLevel < 0)
                {
                    return new ToolResult("Reorder level must be non-negative", "Reorder level must be non-negative");
                }

                _logger.LogInformation("Creating product: {Name} (SKU: {Sku})", name, sku);

                // Ensure we're authenticated
                await _authService.GetValidTokenAsync();

                var newProduct = new Product
                {
                    Name = name.Trim(),
                    Sku = sku.Trim().ToUpperInvariant(), // Standardize SKU format
                    Price = price,
                    ReorderLevel = reorderLevel
                };

                var response = await _siomsApiService.CreateProductAsync(newProduct);

                if (!response.Success)
                {
                    _logger.LogWarning("Failed to create product: {Message}", response.Message);
                    return new ToolResult(
                        response.Message ?? "Failed to create product",
                        response.Message ?? "Failed to create product"
                    );
                }

                var createdProduct = response.Data;
                
                if (createdProduct == null)
                {
                    return new ToolResult(
                        "Product creation succeeded but no product data returned",
                        "Product creation succeeded but no product data returned"
                    );
                }

                var result = new
                {
                    Operation = "CREATE_PRODUCT",
                    Product = new
                    {
                        createdProduct.ProductId,
                        createdProduct.Name,
                        createdProduct.Sku,
                        createdProduct.Price,
                        createdProduct.ReorderLevel,
                        Category = GetProductCategory(createdProduct.Price),
                        PriceCategory = createdProduct.Price < 10 ? "Budget" : createdProduct.Price < 50 ? "Standard" : "Premium"
                    },
                    NextSteps = new[]
                    {
                        "Add initial stock to warehouses using 'add_stock' tool",
                        "Set up vendor information if needed",
                        "Configure product categories and descriptions"
                    },
                    Success = true,
                    Timestamp = DateTime.UtcNow
                };

                return new ToolResult(
                    $"# ✅ Product Created Successfully\n\n" +
                    $"**Product ID:** {createdProduct.ProductId}\n" +
                    $"**Name:** {createdProduct.Name}\n" +
                    $"**SKU:** {createdProduct.Sku}\n" +
                    $"**Price:** ${createdProduct.Price:F2}\n" +
                    $"**Reorder Level:** {createdProduct.ReorderLevel} units\n\n" +
                    $"## Next Steps\n" +
                    $"- Use 'add_stock' tool to add initial inventory\n" +
                    $"- Set up vendor relationships\n" +
                    $"- Configure product categories"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating product: {Name} (SKU: {Sku})", name, sku);
                return new ToolResult(
                    $"Error creating product: {ex.Message}",
                    ex.Message
                );
            }
        }

        #region Helper Methods

        /// <summary>
        /// Categorizes products based on price
        /// </summary>
        private static string GetProductCategory(decimal price)
        {
            return price switch
            {
                < 10 => "Budget",
                < 50 => "Standard",
                < 200 => "Premium",
                _ => "Enterprise"
            };
        }

        /// <summary>
        /// Calculates a distribution score for stock across warehouses (0-1, where 1 is perfectly even)
        /// </summary>
        private static double CalculateDistributionScore(List<WarehouseInventoryDto> warehouseStocks)
        {
            if (warehouseStocks.Count <= 1) return 1.0;

            var quantities = warehouseStocks.Select(ws => ws.Quantity).ToList();
            var totalStock = quantities.Sum();
            
            if (totalStock == 0) return 1.0;

            var averageStock = totalStock / (double)quantities.Count;
            var variance = quantities.Sum(q => Math.Pow(q - averageStock, 2)) / quantities.Count;
            var standardDeviation = Math.Sqrt(variance);
            
            // Normalize to 0-1 scale (lower deviation = higher score)
            return Math.Max(0, 1 - (standardDeviation / Math.Max(averageStock, 1)));
        }

        #endregion
    }
}