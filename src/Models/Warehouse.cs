using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Warehouse model matching SIOMS API Warehouse structure
    /// </summary>
    public class Warehouse
    {
        [JsonProperty("warehouseId")]
        [Range(1, int.MaxValue, ErrorMessage = "Warehouse ID must be a positive integer")]
        public int WarehouseId { get; set; }

        [JsonProperty("id")]
        public int Id
        {
            get => WarehouseId;
            set => WarehouseId = value;
        }

        [JsonProperty("name")]
        [Required(ErrorMessage = "Warehouse name is required")]
        [StringLength(255, ErrorMessage = "Warehouse name cannot exceed 255 characters")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("street")]
        [Required(ErrorMessage = "Street is required")]
        [StringLength(100, ErrorMessage = "Street cannot exceed 100 characters")]
        public string Street { get; set; } = string.Empty;

        [JsonProperty("city")]
        [Required(ErrorMessage = "City is required")]
        [StringLength(100, ErrorMessage = "City cannot exceed 100 characters")]
        public string City { get; set; } = string.Empty;

        [JsonProperty("state")]
        [Required(ErrorMessage = "State is required")]
        [StringLength(50, ErrorMessage = "State cannot exceed 50 characters")]
        public string State { get; set; } = string.Empty;

        [JsonProperty("country")]
        [Required(ErrorMessage = "Country is required")]
        [StringLength(3, ErrorMessage = "Country cannot exceed 3 characters")]
        public string Country { get; set; } = string.Empty;

        /// <summary>
        /// Full address for display purposes
        /// </summary>
        [JsonIgnore]
        public string FullAddress => $"{Street}, {City}, {State}, {Country}";
    }
}