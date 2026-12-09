using DevExpress.Xpo;
using DevExpress.Xpo.DB;
using Shop.Data.Xpo;

var dbFile = Path.Combine(Path.GetTempPath(), "honu-blueprint-shop-xpo.db");
File.Delete(dbFile);
XpoDefault.DataLayer = XpoDefault.GetDataLayer(SQLiteConnectionProvider.GetConnectionString(dbFile), AutoCreateOption.DatabaseAndSchema);
XpoDefault.Session = null;

int orderId;
using (var uow = new UnitOfWork())
{
    var tag = new Tag(uow) { Name = "Sale" };
    var product = new Product(uow) { Code = "P-1", Name = "Keyboard", Price = 990m };
    product.Tags.Add(tag);

    var address = new Address(uow) { Street = "Main Street 1", City = "Brno" };
    var customer = new Customer(uow) { Name = "John Smith", Email = "jan@example.com", CreatedAt = DateTime.Now, ModifiedBy = "admin" };
    customer.Profile = new CustomerProfile(uow) { Note = "regular customer" };
    customer.Addresses.Add(address);

    var order = new Order(uow) { Number = "2026-001", Status = OrderStatus.New, OrderedAt = DateTime.Now, CreatedAt = DateTime.Now, Customer = customer, ShippingAddress = address };
    order.Items.Add(new OrderItem(uow) { Product = product, Quantity = 2, UnitPrice = product.Price });
    order.Payments.Add(new CardPayment(uow) { Amount = 1000m, PaidAt = DateTime.Now, CardLast4 = "4242", AuthCode = "A-1", BillingAddress = address });
    order.Payments.Add(new BankTransfer(uow) { Amount = 500m, PaidAt = DateTime.Now, Iban = "CZ6508000000192000145399" });
    order.Payments.Add(new BankTransfer(uow) { Amount = 480m, PaidAt = DateTime.Now, Iban = "CZ6508000000192000145399" });
    uow.CommitChanges();
    orderId = order.Id;
}

using (var uow = new UnitOfWork())
{
    var c = uow.Query<Customer>().Single();
    Check(c.Profile?.Customer == c, "1:1 Customer.Profile <-> CustomerProfile.Customer");
    Check(c.Orders.Count == 1 && c.Orders[0].Customer == c, "1:N Customer.Orders");
    Check(c is IAuditable { ModifiedBy: "admin" }, "mixin Auditable: Customer implements IAuditable, ModifiedBy stored");
    Check(c.Addresses.Count == 1 && c.Addresses[0].Customers.Contains(c), "M:N Customer.Addresses <-> Address.Customers");
    var order = uow.GetObjectByKey<Order>(orderId);
    Check(order.Total == 1980m, "hand-written partial Order.Total");
    Check(order.Items[0].Product.Tags[0].Name == "Sale", "OrderItem -> Product -> Tags");
    Check(order.ShippingAddress?.City == "Brno", "unidirectional reference Order.ShippingAddress");
    Check(order.Payments.Count == 3 && order.Payments.OfType<BankTransfer>().Count() == 2 && order.Payments.Sum(p => p.Amount) == 1980m,
          "inheritance: Order.Payments to the abstract base holds CardPayment and BankTransfers");
    Check(uow.Query<CardPayment>().Single().BillingAddress?.City == "Brno", "inheritance: relation from a derived entity");
    Check(uow.Query<Payment>().Count() == 3, "inheritance: query over the base");

    order.Payments.ToList().ForEach(p => p.Delete());
    order.Delete();  // Items are [Aggregated] => deleted together with the order
    uow.CommitChanges();
}

using (var uow = new UnitOfWork())
    Check(!uow.Query<OrderItem>().Any(), "aggregated: items deleted with the order");

using (var uow = new UnitOfWork())
{
    new Tag(uow) { Name = "Sale" };
    Check(Throws(uow.CommitChanges), "unique index Tag.Name");
}

using (var uow = new UnitOfWork())
{
    var order = new Order(uow) { Number = "2026-002", OrderedAt = DateTime.Now, CreatedAt = DateTime.Now, Customer = uow.Query<Customer>().Single() };
    order.Payments.Add(new CardPayment(uow) { PaidAt = DateTime.Now, CardLast4 = "1111", AuthCode = "A-2" });
    order.Payments.Add(new BankTransfer(uow) { PaidAt = DateTime.Now, Iban = "X" });
    order.Payments.Add(new BankTransfer(uow) { PaidAt = DateTime.Now, Iban = "X" });
    uow.CommitChanges();
    new CardPayment(uow) { Order = order, PaidAt = DateTime.Now, CardLast4 = "2222", AuthCode = "A-2" };
    Check(Throws(uow.CommitChanges), "inheritance: unique index CardPayment.AuthCode (two BankTransfers without it are fine)");
}

Console.WriteLine("XPO: all OK");

static void Check(bool ok, string what)
{
    Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} {what}");
    if (!ok) Environment.Exit(1);
}
static bool Throws(Action a) { try { a(); return false; } catch { return true; } }
