using CatalogConsolidation;

namespace CatalogConsolidation;

/// <summary>
/// Main entry point for the Catalog Consolidation application.
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("=== Catalog Consolidation System ===\n");

        // Example usage
        var consolidator = new CatalogConsolidation();
        
        // Consolidate products from JSON file
        if (args.Length > 0)
        {
            consolidator.ConsolidateFromJson(args[0]);
        }
        else
        {
            consolidator.ConsolidateFromJson("ProductsEntry.json");
        }
    }
}

