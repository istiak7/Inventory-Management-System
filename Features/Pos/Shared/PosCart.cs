using System.Text.Json;

namespace Inventory_Management_System.Features.Pos.Shared
{
    // A POS cart as the screen holds it. It is stored as JSON on a held sale and handed back
    // unchanged when the sale is resumed. Nothing here is trusted at checkout: prices, stock and
    // discounts are all checked again by create-pos-sale.
    public class PosCart
    {
        public List<PosCartItem> Items { get; set; } = [];
        // "amount" or "percent".
        public string DiscountType { get; set; } = "amount";
        public decimal DiscountValue { get; set; }
        public PosCartCustomer? Customer { get; set; }
        public string? Remarks { get; set; }
    }

    public class PosCartItem
    {
        public int ProductVariantId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string Sku { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal ListPrice { get; set; }
        // Null = sold at the list price.
        public decimal? UnitPrice { get; set; }
        public bool IsSerialized { get; set; }
        public List<string> SerialNumbers { get; set; } = [];
    }

    public class PosCartCustomer
    {
        // Null = a new customer who will be registered with the sale.
        public int? Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        // A new customer to be registered as a credit customer / supplier.
        public bool IsCreditParty { get; set; }
    }

    public static class PosCartJson
    {
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

        public static string Serialize(PosCart cart) => JsonSerializer.Serialize(cart, Options);

        public static PosCart Deserialize(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<PosCart>(json, Options) ?? new PosCart();
            }
            catch (JsonException)
            {
                return new PosCart();
            }
        }
    }
}
