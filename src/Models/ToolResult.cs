namespace sioms_mcp.src.Models
{
    public class ToolResult
    {
        public string Message { get; set; }
        public string? Error { get; set; }

        public ToolResult(string message, string? error = null)
        {
            Message = message;
            Error = error;
        }
    }
}