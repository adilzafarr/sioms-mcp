using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Authentication request model matching SIOMS API AuthRequest structure
    /// </summary>
    public class AuthRequest
    {
        [JsonProperty("username")]
        [Required(ErrorMessage = "Username is required")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 50 characters")]
        public string Username { get; set; } = string.Empty;

        [JsonProperty("password")]
        [Required(ErrorMessage = "Password is required")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters")]
        public string Password { get; set; } = string.Empty;
    }
}