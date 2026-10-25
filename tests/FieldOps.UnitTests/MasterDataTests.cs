using FieldOps.Domain;
using FieldOps.Domain.Entities;

namespace FieldOps.UnitTests;

public class MasterDataTests
{
    [Fact]
    public void Store_trims_values_and_turns_blank_optionals_into_null()
    {
        var store = new Store("  ABC Supermarket ", " King Fahd Rd ", " Riyadh ", "   ", "");

        Assert.Equal("ABC Supermarket", store.Name);
        Assert.Equal("King Fahd Rd", store.Address);
        Assert.Equal("Riyadh", store.City);
        Assert.Null(store.ContactName);
        Assert.Null(store.ContactPhone);
        Assert.True(store.IsActive);
    }

    [Theory]
    [InlineData("", "Address", "City")]
    [InlineData("Name", "  ", "City")]
    [InlineData("Name", "Address", "")]
    public void Store_requires_name_address_and_city(string name, string address, string city)
    {
        Assert.Throws<BusinessRuleException>(() => new Store(name, address, city, null, null));
    }

    [Fact]
    public void Store_deactivate_and_activate()
    {
        var store = new Store("ABC", "Addr", "Riyadh", null, null);
        store.Deactivate();
        Assert.False(store.IsActive);
        store.Activate();
        Assert.True(store.IsActive);
    }

    [Fact]
    public void Product_SKU_is_trimmed_and_upper_cased()
    {
        var product = new Product("  sku-water-500 ", "Water", " ", null);

        Assert.Equal("SKU-WATER-500", product.Sku);
        Assert.Null(product.Brand);
    }

    [Fact]
    public void Product_update_keeps_the_SKU()
    {
        var product = new Product("SKU-1", "Old", null, null);
        product.Update("New", "Brand", "Category");

        Assert.Equal("SKU-1", product.Sku);
        Assert.Equal("New", product.Name);
    }

    [Fact]
    public void Product_is_linked_to_its_import_once_and_for_good()
    {
        var import = new ProductImport("products.xlsx", 1, Guid.NewGuid(), DateTimeOffset.UtcNow);
        var product = new Product("SKU-1", "Imported", null, null);

        product.CreatedBy(import);

        Assert.Same(import, product.Import);
        Assert.Throws<BusinessRuleException>(() => product.CreatedBy(import));
    }

    [Fact]
    public void Product_image_can_be_set_replaced_and_removed_and_hands_back_the_old_key()
    {
        var product = new Product("SKU-1", "Pictured", null, null);

        Assert.Null(product.SetImage("products/1/a.webp"));
        Assert.Equal("products/1/a.webp", product.SetImage("products/1/b.webp"));
        Assert.Equal("products/1/b.webp", product.RemoveImage());
        Assert.Null(product.ImageKey);
        Assert.Null(product.RemoveImage());
        Assert.Throws<BusinessRuleException>(() => product.SetImage(" "));
    }

    [Theory]
    [InlineData("", "Name")]
    [InlineData("SKU-1", " ")]
    public void Product_requires_SKU_and_name(string sku, string name)
    {
        Assert.Throws<BusinessRuleException>(() => new Product(sku, name, null, null));
    }

    [Fact]
    public void ProductImport_trims_the_file_name_and_keeps_who_when_and_how_many()
    {
        var who = Guid.NewGuid();
        var when = new DateTimeOffset(2026, 10, 13, 9, 0, 0, TimeSpan.Zero);

        var import = new ProductImport("  products.xlsx ", 12, who, when);

        Assert.Equal("products.xlsx", import.FileName);
        Assert.Equal(12, import.RowCount);
        Assert.Equal(who, import.ImportedById);
        Assert.Equal(when, import.ImportedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void ProductImport_blank_file_name_becomes_null(string? fileName)
    {
        Assert.Null(new ProductImport(fileName, 1, Guid.NewGuid(), DateTimeOffset.UnixEpoch).FileName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ProductImport_needs_at_least_one_row(int rowCount)
    {
        Assert.Throws<BusinessRuleException>(() => new ProductImport("a.xlsx", rowCount, Guid.NewGuid(), DateTimeOffset.UnixEpoch));
    }
}
