using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Authentication response model matching SIOMS API AuthResponse structure
    /// </summary>
    public class AuthResponse
    {
        [JsonProperty("token")]
        public string Token { get; set; } = string.Empty;

        [JsonProperty("username")]
        public string Username { get; set; } = string.Empty;

        [JsonProperty("role")]
        public string Role { get; set; } = string.Empty;

        [JsonProperty("expiresAt")]
        public DateTime ExpiresAt { get; set; }
    }
}