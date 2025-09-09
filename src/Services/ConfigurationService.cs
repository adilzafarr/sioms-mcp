using Microsoft.Extensions.Configuration;

namespace sioms_mcp.Services
{
    /// <summary>
    /// Configuration service for SIOMS API settings
    /// </summary>
    public class ConfigurationService
    {
        private readonly IConfiguration _configuration;

        public ConfigurationService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public string BaseUrl => _configuration["SiomsApi:BaseUrl"] ?? "http://localhost:5000";
        public string Username => _configuration["SiomsApi:Username"] ?? string.Empty;
        public string Password => _configuration["SiomsApi:Password"] ?? string.Empty;
        public int TokenRefreshMinutes => _configuration.GetValue<int>("SiomsApi:TokenRefreshMinutes", 50);
        public int TimeoutSeconds => _configuration.GetValue<int>("SiomsApi:TimeoutSeconds", 30);

        /// <summary>
        /// Validates that required configuration values are present
        /// </summary>
        /// <returns>True if configuration is valid</returns>
        public bool IsValid()
        {
            return !string.IsNullOrEmpty(BaseUrl) &&
                   !string.IsNullOrEmpty(Username) &&
                   !string.IsNullOrEmpty(Password);
        }

        /// <summary>
        /// Gets validation errors for configuration
        /// </summary>
        /// <returns>List of configuration errors</returns>
        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();

            if (string.IsNullOrEmpty(BaseUrl))
                errors.Add("SiomsApi:BaseUrl is required");
            
            if (string.IsNullOrEmpty(Username))
                errors.Add("SiomsApi:Username is required");
            
            if (string.IsNullOrEmpty(Password))
                errors.Add("SiomsApi:Password is required");

            return errors;
        }
    }
}