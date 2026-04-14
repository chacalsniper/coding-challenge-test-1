using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CatalogConsolidation.Tests;

public class CatalogConsolidationTests : IDisposable
{
    private readonly string _testDbPath;
    private readonly SqliteConnection _connection;

    public CatalogConsolidationTests()
    {
        // Create a temporary database file
        _testDbPath = Path.GetTempFileName() + ".db";
        File.Delete(_testDbPath);

        _connection = new SqliteConnection($"Data Source={_testDbPath}");
        _connection.Open();

        // Create database schema
        using var createProductTable = new SqliteCommand(@"
            CREATE TABLE Product (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Brand TEXT,
                Category TEXT,
                Hash TEXT
            )
        ", _connection);
        createProductTable.ExecuteNonQuery();

        using var createSellerProductTable = new SqliteCommand(@"
            CREATE TABLE SellerProduct (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SellerName TEXT NOT NULL,
                ProductId INTEGER NOT NULL,
                SellerProductId TEXT NOT NULL
            )
        ", _connection);
        createSellerProductTable.ExecuteNonQuery();
    }

    public void Dispose()
    {
        try
        {
            _connection?.Close();
            _connection?.Dispose();
        }
        catch { }
        
        // Wait a bit and retry if file is locked
        if (File.Exists(_testDbPath))
        {
            try
            {
                File.Delete(_testDbPath);
            }
            catch (IOException)
            {
                // File might still be locked, try again after a short delay
                Thread.Sleep(100);
                try
                {
                    File.Delete(_testDbPath);
                }
                catch { }
            }
        }
    }

    [Fact]
    public void CalculateProductHash_Basic_ReturnsConsistentHash()
    {
        var hash1 = CatalogConsolidation.CalculateProductHash("Test Product", "Test Brand", "Test Category");
        var hash2 = CatalogConsolidation.CalculateProductHash("Test Product", "Test Brand", "Test Category");

        // Same input should produce same hash
        Assert.Equal(hash1, hash2);
        // Hash should be 64 characters (SHA256 hex)
        Assert.Equal(64, hash1.Length);
    }

    [Fact]
    public void CalculateProductHash_WithNull_HandlesNullValues()
    {
        var hash1 = CatalogConsolidation.CalculateProductHash("Product", null, null);
        var hash2 = CatalogConsolidation.CalculateProductHash("Product", "", "");

        // None and empty string should produce same hash
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void CalculateProductHash_DifferentProducts_ReturnsDifferentHashes()
    {
        var hash1 = CatalogConsolidation.CalculateProductHash("Product A", "Brand A", "Category A");
        var hash2 = CatalogConsolidation.CalculateProductHash("Product B", "Brand B", "Category B");

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void CalculateProductHash_CaseSensitive_ReturnsDifferentHashes()
    {
        var hash1 = CatalogConsolidation.CalculateProductHash("Product", "Brand", "Category");
        var hash2 = CatalogConsolidation.CalculateProductHash("product", "brand", "category");

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void GetOrCreateProduct_NewProduct_CreatesProduct()
    {
        var consolidator = new CatalogConsolidation(_testDbPath);
        var (productId, isNew) = consolidator.GetOrCreateProduct(_connection, "New Product", "New Brand", "New Category");

        Assert.True(isNew);
        Assert.True(productId > 0);

        // Verify product was inserted
        using var command = new SqliteCommand("SELECT * FROM Product WHERE Id = @id", _connection);
        command.Parameters.AddWithValue("@id", productId);
        using var reader = command.ExecuteReader();

        Assert.True(reader.Read());
        Assert.Equal("New Product", reader.GetString(1)); // Name
        Assert.Equal("New Brand", reader.GetString(2));   // Brand
        Assert.Equal("New Category", reader.GetString(3)); // Category
    }

    [Fact]
    public void GetOrCreateProduct_ExistingProduct_ReturnsExisting()
    {
        var consolidator = new CatalogConsolidation(_testDbPath);

        // Create a product first
        var (productId1, isNew1) = consolidator.GetOrCreateProduct(_connection, "Existing Product", "Brand", "Category");
        Assert.True(isNew1);

        // Try to get/create the same product
        var (productId2, isNew2) = consolidator.GetOrCreateProduct(_connection, "Existing Product", "Brand", "Category");

        // Should return existing product
        Assert.False(isNew2);
        Assert.Equal(productId1, productId2);

        // Verify only one product exists
        using var command = new SqliteCommand("SELECT COUNT(*) FROM Product", _connection);
        var count = (long)command.ExecuteScalar()!;
        Assert.Equal(1, count);
    }

    [Fact]
    public void GetOrCreateProduct_WithNullValues_HandlesNulls()
    {
        var consolidator = new CatalogConsolidation(_testDbPath);
        var (productId, isNew) = consolidator.GetOrCreateProduct(_connection, "Product", null, null);

        Assert.True(isNew);
        Assert.True(productId > 0);

        // Verify product was inserted with NULL values
        using var command = new SqliteCommand("SELECT Brand, Category FROM Product WHERE Id = @id", _connection);
        command.Parameters.AddWithValue("@id", productId);
        using var reader = command.ExecuteReader();

        Assert.True(reader.Read());
        Assert.True(reader.IsDBNull(0)); // Brand
        Assert.True(reader.IsDBNull(1));  // Category
    }

    [Fact]
    public void GetOrCreateProduct_DuplicateDetection_DetectsDuplicates()
    {
        var consolidator = new CatalogConsolidation(_testDbPath);

        // Create product
        var (productId1, _) = consolidator.GetOrCreateProduct(_connection, "Product Name", "Brand Name", "Category Name");

        // Try to create same product (should return existing)
        var (productId2, isNew2) = consolidator.GetOrCreateProduct(_connection, "Product Name", "Brand Name", "Category Name");

        Assert.False(isNew2);
        Assert.Equal(productId1, productId2);

        // Verify only one product in database
        using var command = new SqliteCommand("SELECT COUNT(*) FROM Product", _connection);
        var count = (long)command.ExecuteScalar()!;
        Assert.Equal(1, count);
    }

    [Fact]
    public void ConsolidateFromJson_ValidJson_ConsolidatesProducts()
    {
        // Create test JSON file
        var jsonContent = @"[
            {
                ""Id"": ""test-id-1"",
                ""SellerName"": ""TestSeller"",
                ""Name"": ""Test Product"",
                ""Brand"": ""Test Brand"",
                ""Category"": ""Test Category""
            }
        ]";

        var jsonPath = Path.GetTempFileName() + ".json";
        File.WriteAllText(jsonPath, jsonContent);

        try
        {
            var consolidator = new CatalogConsolidation(_testDbPath);
            consolidator.ConsolidateFromJson(jsonPath);

            // Verify product was created
            using var command = new SqliteCommand("SELECT COUNT(*) FROM Product", _connection);
            var productCount = (long)command.ExecuteScalar()!;
            Assert.Equal(1, productCount);

            // Verify seller product was created
            using var sellerCommand = new SqliteCommand("SELECT COUNT(*) FROM SellerProduct", _connection);
            var sellerProductCount = (long)sellerCommand.ExecuteScalar()!;
            Assert.Equal(1, sellerProductCount);
        }
        finally
        {
            File.Delete(jsonPath);
        }
    }

    [Fact]
    public void CalculateProductHash_Consistency_ReturnsSameHashMultipleTimes()
    {
        var hashes = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            hashes.Add(CatalogConsolidation.CalculateProductHash("Product", "Brand", "Category"));
        }

        // All hashes should be identical
        Assert.All(hashes, h => Assert.Equal(hashes[0], h));
    }

    [Fact]
    public void CalculateProductHash_Unicode_HandlesUnicode()
    {
        var hash1 = CatalogConsolidation.CalculateProductHash("Produto", "Marca", "Categoria");
        var hash2 = CatalogConsolidation.CalculateProductHash("Produto", "Marca", "Categoria");

        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);
    }
}

