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

// inheritance: all payments live in the "payments" collection of the base, with _type
db.Payments().Insert(new Payment[]
{
    new CardPayment { Order = order, Amount = 1000m, PaidAt = DateTime.Now, CardLast4 = "4242", AuthCode = "A-1", BillingAddress = address },
    new BankTransfer { Order = order, Amount = 500m, PaidAt = DateTime.Now, Iban = "CZ6508000000192000145399" },
    new BankTransfer { Order = order, Amount = 480m, PaidAt = DateTime.Now, Iban = "CZ6508000000192000145399" },
});
var payments = db.Payments().Find(x => x.Order.Id == order.Id).ToList();   // inverse Order.Payments
Check(payments.Count == 3 && payments.OfType<BankTransfer>().Count() == 2 && payments.Sum(p => p.Amount) == 1980m,
      "inheritance: Order.Payments to the abstract base holds CardPayment and BankTransfers");
Check(db.GetCollection("payments").FindAll().All(d => d["_type"].IsString), "inheritance: documents carry _type");
Check(db.Payments().Include(x => ((CardPayment)x).BillingAddress).FindAll().OfType<CardPayment>().Single().BillingAddress?.City == "Brno",
      "inheritance: relation from a derived entity");
Check(db.BankTransfers().Count() == 2, "inheritance: typed accessor of a derived entity");
Check(Throws(() => db.Payments().Insert(new CardPayment { Order = order, PaidAt = DateTime.Now, CardLast4 = "1111", AuthCode = "A-1" })),
      "inheritance: unique index CardPayment.AuthCode (two BankTransfers without it are fine)");
Console.WriteLine("LiteDB: all OK");

static void Check(bool ok, string what)
{
    Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} {what}");
    if (!ok) Environment.Exit(1);
}
static bool Throws(Action a) { try { a(); return false; } catch { return true; } }
