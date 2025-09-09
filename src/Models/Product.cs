using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Product model matching SIOMS API Product structure
    /// </summary>
    public class Product
    {
        [JsonProperty("productId")]
        public int ProductId { get; set; }

        [JsonProperty("id")]
        public int Id
        {
            get => ProductId;
            set => ProductId = value;
        }

        [JsonProperty("name")]
        [Required(ErrorMessage = "Product name is required")]
        [StringLength(255, ErrorMessage = "Product name cannot exceed 255 characters")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("sku")]
        [Required(ErrorMessage = "SKU is required")]
        [StringLength(100, ErrorMessage = "SKU cannot exceed 100 characters")]
        public string Sku { get; set; } = string.Empty;

        [JsonProperty("price")]
        [Required(ErrorMessage = "Price is required")]
        [Range(0, double.MaxValue, ErrorMessage = "Price must be non-negative")]
        public decimal Price { get; set; }

        [JsonProperty("reorderLevel")]
        [Required(ErrorMessage = "Reorder level is required")]
        [Range(0, int.MaxValue, ErrorMessage = "Reorder level must be non-negative")]
        public int ReorderLevel { get; set; } = 10;
    }
}