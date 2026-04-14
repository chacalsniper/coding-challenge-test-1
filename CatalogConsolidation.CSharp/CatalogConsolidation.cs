using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace CatalogConsolidation;

/// <summary>
/// Main class for catalog consolidation operations.
/// Provides functionality to consolidate product catalogs from multiple sellers
/// into a unified database using hash-based duplicate detection.
/// </summary>
public class CatalogConsolidation
{
    private readonly string _dbPath;

    /// <summary>
    /// Initializes a new instance of the CatalogConsolidation class.
    /// </summary>
    /// <param name="dbPath">Path to the SQLite database file</param>
    public CatalogConsolidation(string dbPath = "catalog.db")
    {
        _dbPath = dbPath;
    }

    /// <summary>
    /// Calculates SHA256 hash of the tuple (Name, Brand, Category).
    /// </summary>
    /// <param name="name">Product name</param>
    /// <param name="brand">Product brand (optional)</param>
    /// <param name="category">Product category (optional)</param>
    /// <returns>SHA256 hash as hexadecimal string</returns>
    public static string CalculateProductHash(string? name, string? brand, string? category)
    {
        // Handle null values by converting to empty string
        name ??= string.Empty;
        brand ??= string.Empty;
        category ??= string.Empty;

        // Create tuple and convert to string for hashing
        var tupleData = $"('{name}', '{brand}', '{category}')";
        var bytes = Encoding.UTF8.GetBytes(tupleData);

        // Calculate SHA256 hash
        using var sha256 = SHA256.Create();
        var hashBytes = sha256.ComputeHash(bytes);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    /// <summary>
    /// Gets existing product by hash or creates new one.
    /// Uses hash-based duplicate detection to ensure products with
    /// the same (Name, Brand, Category) are not duplicated.
    /// </summary>
    /// <param name="connection">Database connection</param>
    /// <param name="name">Product name</param>
    /// <param name="brand">Product brand (optional)</param>
    /// <param name="category">Product category (optional)</param>
    /// <returns>Tuple of (ProductId, IsNewProduct) where IsNewProduct is true if the product was just created</returns>
    public (long ProductId, bool IsNewProduct) GetOrCreateProduct(
        SqliteConnection connection, 
        string name, 
        string? brand, 
        string? category)
    {
        // Calculate hash
        var productHash = CalculateProductHash(name, brand, category);

        // Check if product with this hash already exists
        using var checkCommand = new SqliteCommand(
            "SELECT Id FROM Product WHERE Hash = @hash",
            connection);
        checkCommand.Parameters.AddWithValue("@hash", productHash);

        var existingId = checkCommand.ExecuteScalar();
        if (existingId != null && existingId != DBNull.Value)
        {
            // Product exists, return its Id and false (not new)
            return ((long)existingId, false);
        }

        // Product doesn't exist, create it
        using var insertCommand = new SqliteCommand(
            "INSERT INTO Product (Name, Brand, Category, Hash) VALUES (@name, @brand, @category, @hash)",
            connection);
        insertCommand.Parameters.AddWithValue("@name", name);
        insertCommand.Parameters.AddWithValue("@brand", brand ?? (object)DBNull.Value);
        insertCommand.Parameters.AddWithValue("@category", category ?? (object)DBNull.Value);
        insertCommand.Parameters.AddWithValue("@hash", productHash);
        insertCommand.ExecuteNonQuery();

        // Get the last insert row ID
        using var lastIdCommand = new SqliteCommand("SELECT last_insert_rowid()", connection);
        var newProductId = (long)lastIdCommand.ExecuteScalar()!;
        return (newProductId, true);
    }

    /// <summary>
    /// Imports and consolidates products from JSON file into database.
    /// Reads product entries from a JSON file and consolidates them
    /// into the database using hash-based duplicate detection.
    /// </summary>
    /// <param name="jsonFilePath">Path to the JSON file containing product entries</param>
    public void ConsolidateFromJson(string jsonFilePath = "ProductsEntry.json")
    {
        Console.WriteLine($"Reading {jsonFilePath}...");

        // Read JSON file
        var jsonContent = File.ReadAllText(jsonFilePath, Encoding.UTF8);
        var productsData = JsonSerializer.Deserialize<List<Dictionary<string, JsonElement>>>(jsonContent)
            ?? throw new InvalidOperationException("Failed to parse JSON file");

        Console.WriteLine($"Found {productsData.Count} entries in JSON file");

        using var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();

        // Statistics
        int newProducts = 0;
        int existingProducts = 0;
        int sellerProductsInserted = 0;
        var errors = new List<string>();

        Console.WriteLine("\nProcessing entries...");

        for (int idx = 0; idx < productsData.Count; idx++)
        {
            try
            {
                var entry = productsData[idx];

                // Extract data from JSON entry
                var sellerProductId = entry.TryGetValue("Id", out var idElement) 
                    ? idElement.GetString() 
                    : null;
                var sellerName = entry.TryGetValue("SellerName", out var sellerElement) 
                    ? sellerElement.GetString() 
                    : null;
                var name = entry.TryGetValue("Name", out var nameElement) 
                    ? nameElement.GetString() 
                    : null;
                var brand = entry.TryGetValue("Brand", out var brandElement) 
                    ? (brandElement.ValueKind == JsonValueKind.Null ? null : brandElement.GetString())
                    : null;
                var category = entry.TryGetValue("Category", out var categoryElement) 
                    ? (categoryElement.ValueKind == JsonValueKind.Null ? null : categoryElement.GetString())
                    : null;

                // Validate required fields
                if (string.IsNullOrWhiteSpace(sellerProductId))
                {
                    errors.Add($"Entry {idx + 1}: Missing Id (SellerProductId)");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(sellerName))
                {
                    errors.Add($"Entry {idx + 1}: Missing SellerName");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(name))
                {
                    errors.Add($"Entry {idx + 1}: Missing Name");
                    continue;
                }

                // Check if this seller product already exists
                using var checkCommand = new SqliteCommand(
                    "SELECT Id FROM SellerProduct WHERE SellerName = @sellerName AND SellerProductId = @sellerProductId",
                    connection);
                checkCommand.Parameters.AddWithValue("@sellerName", sellerName);
                checkCommand.Parameters.AddWithValue("@sellerProductId", sellerProductId);

                if (checkCommand.ExecuteScalar() != null)
                {
                    // Already exists, skip
                    continue;
                }

                // Get or create product in Product table
                var (productId, isNew) = GetOrCreateProduct(connection, name, brand, category);

                if (isNew)
                {
                    newProducts++;
                }
                else
                {
                    existingProducts++;
                }

                // Insert into SellerProduct table
                using var insertCommand = new SqliteCommand(
                    "INSERT INTO SellerProduct (SellerName, ProductId, SellerProductId) VALUES (@sellerName, @productId, @sellerProductId)",
                    connection);
                insertCommand.Parameters.AddWithValue("@sellerName", sellerName);
                insertCommand.Parameters.AddWithValue("@productId", productId);
                insertCommand.Parameters.AddWithValue("@sellerProductId", sellerProductId);
                insertCommand.ExecuteNonQuery();

                sellerProductsInserted++;

                // Progress indicator
                if ((idx + 1) % 100 == 0)
                {
                    Console.WriteLine($"  Processed {idx + 1}/{productsData.Count} entries...");
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Entry {idx + 1}: Error - {ex.Message}");
                continue;
            }
        }

        // Print summary
        Console.WriteLine("\n" + new string('=', 60));
        Console.WriteLine("Catalog Consolidation Summary:");
        Console.WriteLine(new string('=', 60));
        Console.WriteLine($"Total entries processed: {productsData.Count}");
        Console.WriteLine($"New products created: {newProducts}");
        Console.WriteLine($"Existing products referenced: {existingProducts}");
        Console.WriteLine($"Seller products inserted: {sellerProductsInserted}");
        Console.WriteLine($"Errors encountered: {errors.Count}");

        if (errors.Count > 0)
        {
            Console.WriteLine("\nErrors:");
            foreach (var error in errors.Take(10))
            {
                Console.WriteLine($"  - {error}");
            }
            if (errors.Count > 10)
            {
                Console.WriteLine($"  ... and {errors.Count - 10} more errors");
            }
        }

        // Show some sample data
        Console.WriteLine("\n" + new string('=', 60));
        Console.WriteLine("Sample consolidated data:");
        Console.WriteLine(new string('=', 60));
        using var sampleCommand = new SqliteCommand(@"
            SELECT sp.Id, sp.SellerName, sp.SellerProductId, p.Name, p.Brand, p.Category
            FROM SellerProduct sp
            JOIN Product p ON sp.ProductId = p.Id
            ORDER BY sp.Id DESC
            LIMIT 5
        ", connection);

        using var reader = sampleCommand.ExecuteReader();
        while (reader.Read())
        {
            var brandValue = reader.IsDBNull(4) ? "null" : reader.GetString(4);
            var categoryValue = reader.IsDBNull(5) ? "null" : reader.GetString(5);
            Console.WriteLine($"SellerProduct ID: {reader.GetInt64(0)}, Seller: {reader.GetString(1)}, " +
                            $"SellerProductId: {reader.GetString(2)}, Product: {reader.GetString(3)} " +
                            $"({brandValue}, {categoryValue})");
        }
    }
}

