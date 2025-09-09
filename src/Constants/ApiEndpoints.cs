namespace sioms_mcp.Constants
{
    /// <summary>
    /// SIOMS API endpoint constants
    /// </summary>
    public static class ApiEndpoints
    {
        public const string BaseApi = "api";

        // Authentication endpoints
        public static class Auth
        {
            public const string Base = $"{BaseApi}/auth";
            public const string Login = $"{Base}/login";
            public const string Validate = $"{Base}/validate";
            public const string Refresh = $"{Base}/refresh";
            public const string Me = $"{Base}/me";
        }

        // Product endpoints
        public static class Product
        {
            public const string Base = $"{BaseApi}/product";
            public static string ById(int id) => $"{Base}/{id}";
        }

        // Warehouse endpoints
        public static class Warehouse
        {
            public const string Base = $"{BaseApi}/warehouse";
            public static string ById(int id) => $"{Base}/{id}";
            public static string Inventory(int id) => $"{Base}/{id}/inventory";
            public const string AllInventory = $"{Base}/inventory";
            public static string Stock(int warehouseId, int productId) => $"{Base}/{warehouseId}/stock/{productId}";
            public static string AddStock(int warehouseId, int productId) => $"{Base}/{warehouseId}/stock/{productId}/add";
            public static string RemoveStock(int warehouseId, int productId) => $"{Base}/{warehouseId}/stock/{productId}/remove";
            public static string LowStock(int id) => $"{Base}/{id}/low-stock";
            public static string TotalStock(int productId) => $"{Base}/stock/product/{productId}/total";
        }
    }
}