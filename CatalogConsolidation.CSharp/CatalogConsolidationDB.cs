using Microsoft.Data.Sqlite;

namespace CatalogConsolidation;

/// <summary>
/// Database interface for Catalog Consolidation system.
/// Provides methods for querying and manipulating the consolidated catalog database.
/// </summary>
public class CatalogConsolidationDB
{
    private readonly string _dbPath;

    /// <summary>
    /// Initializes a new instance of the CatalogConsolidationDB class.
    /// </summary>
    /// <param name="dbPath">Path to the SQLite database file</param>
    public CatalogConsolidationDB(string dbPath = "catalog.db")
    {
        _dbPath = dbPath;
    }

    /// <summary>
    /// Creates a connection to the database.
    /// </summary>
    /// <returns>SQLite connection object</returns>
    private SqliteConnection GetConnection()
    {
        return new SqliteConnection($"Data Source={_dbPath}");
    }

    /// <summary>
    /// Gets all products from the database.
    /// </summary>
    /// <param name="limit">Optional limit on number of products to return</param>
    /// <returns>List of product dictionaries</returns>
    public List<Dictionary<string, object?>> GetAllProducts(int? limit = null)
    {
        using var connection = GetConnection();
        connection.Open();

        var query = "SELECT * FROM Product";
        if (limit.HasValue)
        {
            query += $" LIMIT {limit.Value}";
        }

        using var command = new SqliteCommand(query, connection);
        using var reader = command.ExecuteReader();

        var products = new List<Dictionary<string, object?>>();
        while (reader.Read())
        {
            var product = new Dictionary<string, object?>();
            for (int i = 0; i < reader.FieldCount; i++)
            {
                var fieldName = reader.GetName(i);
                product[fieldName] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }
            products.Add(product);
        }

        return products;
    }

    /// <summary>
    /// Gets a single product by ID.
    /// </summary>
    /// <param name="productId">The product ID to retrieve</param>
    /// <returns>Product dictionary or null if not found</returns>
    public Dictionary<string, object?>? GetProductById(long productId)
    {
        using var connection = GetConnection();
        connection.Open();

        using var command = new SqliteCommand("SELECT * FROM Product WHERE Id = @id", connection);
        command.Parameters.AddWithValue("@id", productId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var product = new Dictionary<string, object?>();
        for (int i = 0; i < reader.FieldCount; i++)
        {
            var fieldName = reader.GetName(i);
            product[fieldName] = reader.IsDBNull(i) ? null : reader.GetValue(i);
        }

        return product;
    }

    /// <summary>
    /// Searches products by name, brand, or category.
    /// </summary>
    /// <param name="name">Product name to search for (partial match)</param>
    /// <param name="brand">Brand name to search for (partial match)</param>
    /// <param name="category">Category to search for (partial match)</param>
    /// <param name="limit">Optional limit on number of results</param>
    /// <returns>List of matching product dictionaries</returns>
    public List<Dictionary<string, object?>> SearchProducts(
        string? name = null,
        string? brand = null,
        string? category = null,
        int? limit = null)
    {
        using var connection = GetConnection();
        connection.Open();

        var conditions = new List<string>();
        var parameters = new List<SqliteParameter>();

        if (!string.IsNullOrWhiteSpace(name))
        {
            conditions.Add("Name LIKE @name");
            parameters.Add(new SqliteParameter("@name", $"%{name}%"));
        }
        if (!string.IsNullOrWhiteSpace(brand))
        {
            conditions.Add("Brand LIKE @brand");
            parameters.Add(new SqliteParameter("@brand", $"%{brand}%"));
        }
        if (!string.IsNullOrWhiteSpace(category))
        {
            conditions.Add("Category LIKE @category");
            parameters.Add(new SqliteParameter("@category", $"%{category}%"));
        }

        var query = "SELECT * FROM Product";
        if (conditions.Count > 0)
        {
            query += " WHERE " + string.Join(" AND ", conditions);
        }
        if (limit.HasValue)
        {
            query += $" LIMIT {limit.Value}";
        }

        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddRange(parameters.ToArray());

        using var reader = command.ExecuteReader();
        var products = new List<Dictionary<string, object?>>();
        while (reader.Read())
        {
            var product = new Dictionary<string, object?>();
            for (int i = 0; i < reader.FieldCount; i++)
            {
                var fieldName = reader.GetName(i);
                product[fieldName] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }
            products.Add(product);
        }

        return products;
    }

    /// <summary>
    /// Gets all products in a specific category.
    /// </summary>
    /// <param name="category">Category name to filter by</param>
    /// <returns>List of products in the specified category</returns>
    public List<Dictionary<string, object?>> GetProductsByCategory(string category)
    {
        return SearchProducts(category: category);
    }
}

