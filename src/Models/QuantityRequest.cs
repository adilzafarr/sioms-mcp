using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Quantity request model for stock operations matching SIOMS API structure
    /// </summary>
    public class QuantityRequest
    {
        [JsonProperty("quantity")]
        [Required(ErrorMessage = "Quantity is required")]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be a positive integer")]
        public int Quantity { get; set; }
    }
}