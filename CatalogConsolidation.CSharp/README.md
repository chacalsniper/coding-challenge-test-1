# Catalog Consolidation System - C# Implementation

A professional C# (.NET 8.0) implementation of the Catalog Consolidation system for consolidating product catalogs from multiple sellers into a unified database, using hash-based duplicate detection to prevent product duplication while maintaining seller-product relationships.

## Features

- **Hash-based Duplicate Detection**: Uses SHA256 hashing of (Name, Brand, Category) tuples to identify and prevent duplicate products
- **Multi-Seller Support**: Allows multiple sellers to reference the same product without duplication
- **Data Integrity**: Maintains relationships between sellers and products while consolidating the catalog
- **Comprehensive Testing**: Full unit test coverage using xUnit
- **Professional Architecture**: Clean, modular design with proper separation of concerns
- **.NET 8.0**: Built on the latest .NET framework

## Requirements

- .NET 8.0 SDK or later
- SQLite (via Microsoft.Data.Sqlite package)

## Project Structure

```
CatalogConsolidation.CSharp/
├── CatalogConsolidation.csproj      # Main project file
├── CatalogConsolidation.cs          # Main consolidation class
├── CatalogConsolidationDB.cs        # Database interface utilities
├── CatalogConsolidationSetup.cs     # Setup and initialization utilities
├── Program.cs                        # Application entry point
├── Tests/
│   └── CatalogConsolidationTests.cs  # Unit tests
└── README.md                         # This file
```

## Installation

1. Ensure you have .NET 8.0 SDK installed
2. Navigate to the project directory
3. Restore NuGet packages:
   ```bash
   dotnet restore
   ```

## Quick Start

### 1. Build the Project

```bash
dotnet build
```

### 2. Initialize the Database Hash Column

```csharp
using CatalogConsolidation;

var setup = new CatalogConsolidationSetup("catalog.db");
setup.InitializeHashColumn();
```

### 3. Consolidate Products from JSON

```csharp
using CatalogConsolidation;

var consolidator = new CatalogConsolidation("catalog.db");
consolidator.ConsolidateFromJson("ProductsEntry.json");
```

### 4. Query the Consolidated Catalog

```csharp
using CatalogConsolidation;

var db = new CatalogConsolidationDB("catalog.db");
var products = db.GetAllProducts(limit: 10);
foreach (var product in products)
{
    Console.WriteLine($"{product["Name"]} - {product["Brand"]}");
}
```

## Usage Examples

### Basic Consolidation

```csharp
using CatalogConsolidation;

// Initialize the consolidator
var consolidator = new CatalogConsolidation(dbPath: "catalog.db");

// Consolidate products from JSON file
consolidator.ConsolidateFromJson("ProductsEntry.json");
```

### Database Operations

```csharp
using CatalogConsolidation;

var db = new CatalogConsolidationDB("catalog.db");

// Get all products
var products = db.GetAllProducts();

// Search products
var results = db.SearchProducts(name: "laptop", brand: "Dell", limit: 10);

// Get product by ID
var product = db.GetProductById(1);

// Get products by category
var electronics = db.GetProductsByCategory("Electronics");
```

### Hash Calculation

```csharp
using CatalogConsolidation;

var hashValue = CatalogConsolidation.CalculateProductHash(
    name: "Product Name",
    brand: "Brand Name",
    category: "Category Name"
);
```

## Running the Application

```bash
# Run with default JSON file
dotnet run

# Run with custom JSON file
dotnet run -- ProductsEntry.json
```

## Running Tests

```bash
# Run all tests
dotnet test

# Run tests with detailed output
dotnet test --verbosity detailed

# Run specific test class
dotnet test --filter "FullyQualifiedName~CatalogConsolidationTests"
```

## Database Schema

### Product Table
- `Id` (INTEGER, PRIMARY KEY) - Unique product identifier
- `Name` (TEXT, NOT NULL) - Product name
- `Brand` (TEXT) - Product brand
- `Category` (TEXT) - Product category
- `Hash` (TEXT) - SHA256 hash of (Name, Brand, Category)

### SellerProduct Table
- `Id` (INTEGER, PRIMARY KEY) - Unique relationship identifier
- `SellerName` (TEXT, NOT NULL) - Name of the seller
- `ProductId` (INTEGER, NOT NULL) - Foreign key to Product.Id
- `SellerProductId` (TEXT, NOT NULL) - Seller's own product identifier

## How It Works

1. **Hash Calculation**: Each product's (Name, Brand, Category) tuple is hashed using SHA256
2. **Duplicate Detection**: Before inserting a product, the system checks if a product with the same hash already exists
3. **Product Consolidation**: If a product exists, it reuses the existing product ID instead of creating a duplicate
4. **Seller Relationships**: Multiple sellers can reference the same product, creating multiple SellerProduct entries but only one Product entry

## API Reference

### CatalogConsolidation

Main class for catalog consolidation operations.

#### Methods

- `CalculateProductHash(name, brand, category)` - Static method to calculate product hash
- `GetOrCreateProduct(connection, name, brand, category)` - Get existing or create new product
- `ConsolidateFromJson(jsonFilePath)` - Consolidate products from JSON file

### CatalogConsolidationDB

Database interface for querying the consolidated catalog.

#### Methods

- `GetAllProducts(limit?)` - Get all products
- `GetProductById(productId)` - Get product by ID
- `SearchProducts(name?, brand?, category?, limit?)` - Search products
- `GetProductsByCategory(category)` - Get products by category

### CatalogConsolidationSetup

Setup utilities for database initialization.

#### Methods

- `InitializeHashColumn()` - Add and populate hash column in Product table
- `CalculateProductHash(name, brand, category)` - Static method to calculate product hash

## Differences from Python Version

- Uses `Dictionary<string, object?>` instead of Python dictionaries
- Uses nullable reference types (`string?`) for optional parameters
- Uses xUnit for testing instead of unittest
- Uses `System.Text.Json` for JSON parsing instead of `json` module
- Uses `Microsoft.Data.Sqlite` instead of `sqlite3` module

## License

This project is part of a coding challenge.

## Author

Catalog Consolidation System - C# Professional Implementation

