using sioms_mcp.Models;

namespace sioms_mcp.Services
{
    /// <summary>
    /// Interface for authentication service
    /// </summary>
    public interface IAuthService
    {
        /// <summary>
        /// Gets a valid JWT token, refreshing if necessary
        /// </summary>
        /// <returns>Valid JWT token</returns>
        Task<string> GetValidTokenAsync();

        /// <summary>
        /// Authenticates with username and password
        /// </summary>
        /// <param name="username">Username</param>
        /// <param name="password">Password</param>
        /// <returns>True if authentication successful</returns>
        Task<bool> LoginAsync(string username, string password);

        /// <summary>
        /// Validates if the current token is still valid
        /// </summary>
        /// <param name="token">JWT token to validate</param>
        /// <returns>True if token is valid</returns>
        Task<bool> ValidateTokenAsync(string token);

        /// <summary>
        /// Refreshes the current JWT token
        /// </summary>
        /// <returns>True if refresh successful</returns>
        Task<bool> RefreshTokenAsync();

        /// <summary>
        /// Gets the current authentication status
        /// </summary>
        /// <returns>True if currently authenticated</returns>
        bool IsAuthenticated { get; }

        /// <summary>
        /// Gets the current user information if authenticated
        /// </summary>
        /// <returns>User information or null if not authenticated</returns>
        AuthResponse? CurrentUser { get; }
    }
}