using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using sioms_mcp.Services;

namespace sioms_mcp.Handlers
{
    /// <summary>
    /// HTTP delegating handler that automatically adds JWT authentication tokens to requests
    /// </summary>
    public class AuthHandler : DelegatingHandler
    {
        private readonly IAuthService _authService;
        private readonly ILogger<AuthHandler> _logger;

        public AuthHandler(IAuthService authService, ILogger<AuthHandler> logger)
        {
            _authService = authService;
            _logger = logger;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // Skip authentication for login endpoints
            if (IsAuthEndpoint(request.RequestUri))
            {
                _logger.LogDebug("Skipping authentication for auth endpoint: {Uri}", request.RequestUri);
                return await base.SendAsync(request, cancellationToken);
            }

            try
            {
                // Get a valid token from the auth service
                var token = await _authService.GetValidTokenAsync();
                
                // Add the token to the Authorization header
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                
                _logger.LogDebug("Added authentication token to request: {Method} {Uri}", 
                    request.Method, request.RequestUri);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to add authentication token to request: {Method} {Uri}", 
                    request.Method, request.RequestUri);
                
                // Continue without token - let the API return 401 if needed
            }

            return await base.SendAsync(request, cancellationToken);
        }

        private static bool IsAuthEndpoint(Uri? requestUri)
        {
            if (requestUri == null) return false;
            
            var path = requestUri.AbsolutePath.ToLowerInvariant();
            return path.Contains("/auth/login") || 
                   path.Contains("/auth/register") ||
                   path.Contains("/auth/refresh");
        }
    }
}