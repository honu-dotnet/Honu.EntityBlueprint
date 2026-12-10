namespace Shop.Client.Dto;

// Hand-written part – the generator never overwrites it.
public partial class Order
{
    public decimal Total => Items.Sum(i => i.Quantity * i.UnitPrice);
}
