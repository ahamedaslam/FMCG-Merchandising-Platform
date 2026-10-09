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

    [Theory]
    [InlineData("", "Name")]
    [InlineData("SKU-1", " ")]
    public void Product_requires_SKU_and_name(string sku, string name)
    {
        Assert.Throws<BusinessRuleException>(() => new Product(sku, name, null, null));
    }
}
