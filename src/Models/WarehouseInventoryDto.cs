using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Warehouse inventory DTO matching SIOMS API WarehouseInventoryDto structure
    /// </summary>
    public class WarehouseInventoryDto
    {
        [JsonProperty("warehouseId")]
        public int WarehouseId { get; set; }

        [JsonProperty("warehouseName")]
        public string WarehouseName { get; set; } = string.Empty;

        [JsonProperty("productId")]
        public int ProductId { get; set; }

        [JsonProperty("productName")]
        public string ProductName { get; set; } = string.Empty;

        [JsonProperty("sku")]
        public string Sku { get; set; } = string.Empty;

        [JsonProperty("quantity")]
        public int Quantity { get; set; }

        [JsonProperty("price")]
        public decimal Price { get; set; }

        [JsonProperty("reorderLevel")]
        public int ReorderLevel { get; set; }

        /// <summary>
        /// Indicates if the stock level is below the reorder level
        /// </summary>
        [JsonProperty("isLowStock")]
        public bool IsLowStock => Quantity <= ReorderLevel;

        /// <summary>
        /// Total value of inventory for this product in this warehouse
        /// </summary>
        [JsonProperty("totalValue")]
        public decimal TotalValue => Quantity * Price;
    }
}