using LiteDB;
using Shop.Data.LiteDb;

using var db = new LiteDatabase(new MemoryStream());
db.EnsureIndexes();

var tag = new Tag { Name = "Sale" };
db.Tags().Insert(tag);
var product = new Product { Code = "P-1", Name = "Keyboard", Price = 990m, Tags = { tag } };
db.Products().Insert(product);
var address = new Address { Street = "Main Street 1", City = "Brno" };
db.Addresses().Insert(address);
var customer = new Customer
{
    Name = "John Smith", Email = "jan@example.com", CreatedAt = DateTime.Now, ModifiedBy = "admin",
    Profile = new CustomerProfile { Note = "regular customer" },   // embedded document
    Addresses = { address },                                     // [BsonRef] list
};
db.Customers().Insert(customer);
var order = new Order
{
    Number = "2026-001", Status = OrderStatus.New, OrderedAt = DateTime.Now, CreatedAt = DateTime.Now,
    Customer = customer, ShippingAddress = address,
    Items = { new OrderItem { Product = product, Quantity = 2, UnitPrice = product.Price } },   // embedded
};
db.Orders().Insert(order);

var raw = db.GetCollection("orders").FindById(order.Id);
Check(raw["Items"].AsArray.Count == 1 && raw["Customer"]["$ref"] == "customers", "document: Items embedded, Customer as DbRef");

var c = db.Customers().Include(x => x.Addresses).FindById(customer.Id);
Check(c.Profile?.Note == "regular customer", "owned 1:1 Customer.Profile embedded");
Check(c.Addresses.Single().City == "Brno", "M:N Customer.Addresses via [BsonRef]");
Check(c is IAuditable { ModifiedBy: "admin" }, "mixin Auditable: Customer implements IAuditable, ModifiedBy stored");

var o = db.Orders().Include(x => x.Customer).Include(x => x.ShippingAddress).Include("$.Items[*].Product").FindById(order.Id);
Check(o.Customer.Name == "John Smith", "reference Order.Customer");
Check(o.Items[0].Product.Name == "Keyboard", "OrderItem.Product inside an embedded document");
Check(o.Total == 1980m, "hand-written partial Order.Total");

// queries for the "inverse" sides of relations, as suggested by comments in the generated code
Check(db.Orders().Find(x => x.Customer.Id == customer.Id).Count() == 1, "inverse Customer.Orders via query");
Check(db.Customers().Find(x => x.Addresses.Select(r => r.Id).Contains(address.Id)).Count() == 1, "inverse Address.Customers via query");

Check(Throws(() => db.Tags().Insert(new Tag { Name = "Sale" })), "unique index Tag.Name");
Console.WriteLine("LiteDB: all OK");

static void Check(bool ok, string what)
{
    Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} {what}");
    if (!ok) Environment.Exit(1);
}
static bool Throws(Action a) { try { a(); return false; } catch { return true; } }
