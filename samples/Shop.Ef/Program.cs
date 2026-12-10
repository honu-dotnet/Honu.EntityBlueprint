using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shop.Data.Ef;

var dbFile = Path.Combine(Path.GetTempPath(), "honu-blueprint-shop-ef.db");
File.Delete(dbFile);
var options = new DbContextOptionsBuilder<ShopDbContext>().UseSqlite($"Data Source={dbFile}").Options;

using (var db = new ShopDbContext(options))
{
    db.Database.EnsureCreated();
    if (args.Contains("--sql")) Console.WriteLine(db.Database.GenerateCreateScript());

    var tag = new Tag { Name = "Sale" };
    var product = new Product { Code = "P-1", Name = "Keyboard", Price = 990m, Tags = { tag } };
    var address = new Address { Street = "Main Street 1", City = "Brno" };
    var customer = new Customer
    {
        Name = "John Smith", Email = "jan@example.com", CreatedAt = DateTime.Now, ModifiedBy = "admin",
        Profile = new CustomerProfile { Note = "regular customer" },
        Addresses = { address },
    };
    var order = new Order
    {
        Number = "2026-001", Status = OrderStatus.New, OrderedAt = DateTime.Now, CreatedAt = DateTime.Now,
        Customer = customer, ShippingAddress = address,
        Items = { new OrderItem { Product = product, Quantity = 2, UnitPrice = product.Price } },
        Payments =
        {
            new CardPayment { Amount = 1000m, PaidAt = DateTime.Now, CardLast4 = "4242", AuthCode = "A-1", BillingAddress = address },
            new BankTransfer { Amount = 500m, PaidAt = DateTime.Now, Iban = "CZ6508000000192000145399" },
            new BankTransfer { Amount = 480m, PaidAt = DateTime.Now, Iban = "CZ6508000000192000145399" },
        },
    };
    db.Add(order);
    db.SaveChanges();
}

using (var db = new ShopDbContext(options))
{
    var c = db.Customers.Include(x => x.Profile).Include(x => x.Orders).Include(x => x.Addresses).ThenInclude(a => a.Customers).Single();
    Check(c.Profile?.Customer == c, "1:1 Customer.Profile <-> CustomerProfile.Customer");
    Check(c.Orders.Count == 1, "1:N Customer.Orders");
    Check(c is IAuditable { ModifiedBy: "admin" }, "mixin Auditable: Customer implements IAuditable, ModifiedBy stored");
    Check(c.Addresses.Single().Customers.Contains(c), "M:N Customer.Addresses <-> Address.Customers");

    var order = db.Orders.Include(o => o.Items).ThenInclude(i => i.Product).ThenInclude(p => p.Tags).Include(o => o.ShippingAddress).Single();
    Check(order.Total == 1980m, "hand-written partial Order.Total");
    Check(order.Items[0].Product.Tags[0].Name == "Sale", "OrderItem -> Product -> Tags");
    Check(order.ShippingAddress?.City == "Brno", "unidirectional reference Order.ShippingAddress");
    Check(db.Model.FindEntityType(typeof(Product))!.GetTableName() == "CatalogProducts", "hint ef.table");
    Check(db.Model.FindEntityType(typeof(Product))!.FindProperty("Price")!.GetColumnName() == "ListPrice", "hint ef.column");

    var payments = db.Payments.Where(p => p.Order.Id == order.Id).ToList();
    Check(payments.Count == 3 && payments.OfType<BankTransfer>().Count() == 2 && payments.Sum(p => p.Amount) == 1980m,
          "inheritance: Order.Payments to the abstract base holds CardPayment and BankTransfers");
    Check(db.CardPayments.Include(p => p.BillingAddress).Single().BillingAddress?.City == "Brno", "inheritance: relation from a derived entity");
    Check(db.Model.FindEntityType(typeof(BankTransfer))!.GetTableName() == "Payments", "inheritance: one table per hierarchy (TPH)");
    db.Add(new CardPayment { Order = order, PaidAt = DateTime.Now, CardLast4 = "1111", AuthCode = "A-1" });
    Check(Throws(() => db.SaveChanges()), "inheritance: unique index CardPayment.AuthCode (two BankTransfers without it are fine)");
    db.ChangeTracker.Clear();

    // Restrict: the customer has an order (EF refuses already on Remove because the order is loaded)
    Check(Throws(() => { db.Remove(c); db.SaveChanges(); }), "OnDelete Restrict: a customer with an order cannot be deleted");
    db.ChangeTracker.Clear();

    db.RemoveRange(db.Payments);     // Payment.Order is required => Restrict
    db.Remove(db.Orders.Single());   // Items are owned => Cascade
    db.SaveChanges();
    Check(!db.Set<OrderItem>().Any(), "owned => cascade: items deleted with the order");

    db.Add(new Tag { Name = "Sale" });
    Check(Throws(() => db.SaveChanges()), "unique index Tag.Name");
}

SqliteConnection.ClearAllPools();
Console.WriteLine("EF Core: all OK");

static void Check(bool ok, string what)
{
    Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} {what}");
    if (!ok) Environment.Exit(1);
}
static bool Throws(Action a) { try { a(); return false; } catch { return true; } }
