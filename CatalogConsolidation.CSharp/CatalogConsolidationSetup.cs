using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace CatalogConsolidation;

/// <summary>
/// Setup utilities for Catalog Consolidation system.
/// Provides initialization functions for database schema setup and hash column initialization.
/// </summary>
public class CatalogConsolidationSetup
{
    private readonly string _dbPath;

    /// <summary>
    /// Initializes a new instance of the CatalogConsolidationSetup class.
    /// </summary>
    /// <param name="dbPath">Path to the SQLite database file</param>
    public CatalogConsolidationSetup(string dbPath = "catalog.db")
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
    /// Adds a hash column to the Product table and populates it.
    /// This method adds a Hash column to the Product table if it doesn't exist,
    /// and populates it with SHA256 hashes of (Name, Brand, Category) tuples
    /// for all existing products.
    /// </summary>
    public void InitializeHashColumn()
    {
        using var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();

        try
        {
            // Check if column already exists
            using var checkCommand = new SqliteCommand("PRAGMA table_info(Product)", connection);
            using var reader = checkCommand.ExecuteReader();

            bool hashColumnExists = false;
            while (reader.Read())
            {
                if (reader.GetString(1) == "Hash")
                {
                    hashColumnExists = true;
                    break;
                }
            }
            reader.Close();

            if (hashColumnExists)
            {
                Console.WriteLine("Hash column already exists. Skipping creation.");
                return;
            }

            // Add the new column
            Console.WriteLine("Adding 'Hash' column to Product table...");
            using var alterCommand = new SqliteCommand("ALTER TABLE Product ADD COLUMN Hash TEXT", connection);
            alterCommand.ExecuteNonQuery();

            // Get all products
            Console.WriteLine("Fetching all products...");
            using var selectCommand = new SqliteCommand("SELECT Id, Name, Brand, Category FROM Product", connection);
            using var productsReader = selectCommand.ExecuteReader();

            var products = new List<(long Id, string? Name, string? Brand, string? Category)>();
            while (productsReader.Read())
            {
                products.Add((
                    productsReader.GetInt64(0),
                    productsReader.IsDBNull(1) ? null : productsReader.GetString(1),
                    productsReader.IsDBNull(2) ? null : productsReader.GetString(2),
                    productsReader.IsDBNull(3) ? null : productsReader.GetString(3)
                ));
            }
            productsReader.Close();

            Console.WriteLine($"Calculating hashes for {products.Count} products...");

            // Calculate and update hash for each product
            int updated = 0;
            foreach (var (id, name, brand, category) in products)
            {
                // Calculate hash
                var hashValue = CalculateProductHash(name, brand, category);

                // Update the product with the hash
                using var updateCommand = new SqliteCommand(
                    "UPDATE Product SET Hash = @hash WHERE Id = @id",
                    connection);
                updateCommand.Parameters.AddWithValue("@hash", hashValue);
                updateCommand.Parameters.AddWithValue("@id", id);
                updateCommand.ExecuteNonQuery();

                updated++;

                if (updated % 100 == 0)
                {
                    Console.WriteLine($"  Processed {updated} products...");
                }
            }

            Console.WriteLine($"\nSuccessfully added hash column and populated {updated} products!");

            // Show a sample
            using var sampleCommand = new SqliteCommand(
                "SELECT Id, Name, Brand, Category, Hash FROM Product LIMIT 3",
                connection);
            using var sampleReader = sampleCommand.ExecuteReader();

            Console.WriteLine("\nSample hashes:");
            Console.WriteLine(new string('-', 80));
            while (sampleReader.Read())
            {
                var hash = sampleReader.IsDBNull(4) ? "" : sampleReader.GetString(4);
                Console.WriteLine($"ID: {sampleReader.GetInt64(0)}, Name: {sampleReader.GetString(1)}, Hash: {hash[..Math.Min(16, hash.Length)]}...");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
            throw;
        }
    }
}

