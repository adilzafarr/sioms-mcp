using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Warehouse stock model matching SIOMS API WarehouseStock structure
    /// </summary>
    public class WarehouseStock
    {
        [JsonProperty("warehouseId")]
        [Range(1, int.MaxValue, ErrorMessage = "Warehouse ID must be a positive integer")]
        public int WarehouseId { get; set; }

        [JsonProperty("productId")]
        [Range(1, int.MaxValue, ErrorMessage = "Product ID must be a positive integer")]
        public int ProductId { get; set; }

        [JsonProperty("quantity")]
        [Required(ErrorMessage = "Quantity is required")]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity must be non-negative")]
        public int Quantity { get; set; }

        // Navigation properties (optional, for detailed responses)
        [JsonProperty("warehouse")]
        public Warehouse? Warehouse { get; set; }

        [JsonProperty("product")]
        public Product? Product { get; set; }

        /// <summary>
        /// Indicates if the stock level is below the reorder level
        /// </summary>
        [JsonIgnore]
        public bool IsLowStock => Product != null && Quantity <= Product.ReorderLevel;
    }
}