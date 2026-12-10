using System.ComponentModel;
using System.Text.Json;
using Shop.Client.Dto;

// PropertyChanged: raised once per real change, with the property name
var order = new Order { Number = "2026-001" };
var changed = Track(order);
order.Number = "2026-001";
order.Status = OrderStatus.Paid;
order.CustomerId = 7;
order.ShippingAddress = new Address { Street = "Main Street 1", City = "Brno" };
Check(changed.SequenceEqual(["Status", "CustomerId", "ShippingAddress"]), "PropertyChanged only on change, with the property name");

var customer = new Customer { Name = "John Smith" };
changed = Track(customer);
customer.ModifiedBy = "admin";
Check(customer is IAuditable && changed.SequenceEqual(["ModifiedBy"]), "mixin Auditable: Customer implements IAuditable, mixin property notifies");

var card = new CardPayment { CardLast4 = "4242" };
changed = Track(card);
card.Amount = 1000m;
card.AuthCode = "A-1";
Check(card is INotifyPropertyChanged && changed.SequenceEqual(["Amount", "AuthCode"]), "inheritance: inherited and own properties notify");

// a response as an OData service would send it, with $expand=Items,Payments
const string json = """
{
  "Id": 1, "Number": "2026-001", "Status": 1, "OrderedAt": "2026-12-10T10:00:00", "CreatedAt": "2026-12-10T10:00:00",
  "CustomerId": 7, "ShippingAddressId": null,
  "Items": [ { "Id": 10, "OrderId": 1, "ProductId": 3, "Quantity": 2, "UnitPrice": 990 } ],
  "Payments": [
    { "@odata.type": "#Shop.CardPayment", "Id": 20, "OrderId": 1, "Amount": 1000, "PaidAt": "2026-12-10T10:05:00", "CardLast4": "4242", "AuthCode": "A-1" },
    { "@odata.type": "#Shop.BankTransfer", "Id": 21, "OrderId": 1, "Amount": 980, "PaidAt": "2026-12-11T09:00:00", "Iban": "CZ6508000000192000145399" }
  ]
}
""";
// OData does not promise "@odata.type" as the first property of an object
var options = new JsonSerializerOptions { AllowOutOfOrderMetadataProperties = true };
var o = JsonSerializer.Deserialize<Order>(json, options)!;
Check(o.Status == OrderStatus.Paid && o.CustomerId == 7 && o.Customer is null && o.ShippingAddressId is null,
      "deserialize: properties and foreign keys; a navigation that was not expanded stays null");
Check(o.Items.Single().ProductId == 3 && o.Total == 1980m, "deserialize: expanded collection; hand-written partial Order.Total");
Check(o.Payments.OfType<CardPayment>().Single().AuthCode == "A-1" && o.Payments.OfType<BankTransfer>().Count() == 1,
      "inheritance: derived types via [JsonDerivedType] in a hand-written partial");

var back = JsonSerializer.Deserialize<Order>(JsonSerializer.Serialize(o, options), options)!;
Check(back.Number == o.Number && back.Payments.Count == 2 && back.Items.Count == 1, "serialize and read back");
Console.WriteLine("DTO: all OK");

static List<string> Track(INotifyPropertyChanged source)
{
    var names = new List<string>();
    source.PropertyChanged += (_, e) => names.Add(e.PropertyName!);
    return names;
}
static void Check(bool ok, string what)
{
    Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} {what}");
    if (!ok) Environment.Exit(1);
}
