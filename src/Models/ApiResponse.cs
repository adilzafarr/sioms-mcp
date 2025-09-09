using Newtonsoft.Json;

namespace sioms_mcp.Models
{
    /// <summary>
    /// Generic API response wrapper matching SIOMS API format
    /// </summary>
    /// <typeparam name="T">The data type being returned</typeparam>
    public class ApiResponse<T>
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; } = string.Empty;

        [JsonProperty("data")]
        public T? Data { get; set; }
    }
}