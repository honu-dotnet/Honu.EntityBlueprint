# Honu.EntityBlueprint.Tool

**Describe your domain model once. Generate XPO, Entity Framework Core and LiteDB code, and an ER
diagram, from it.**

This package installs the `honu-blueprint` command. You write entities and relations in a
**blueprint**, a compact YAML file, and the command turns it into `partial` classes for the
persistence layer you use. Your own code lives in the other half of each class and is never
overwritten.

## Install

```powershell
dotnet tool install --global Honu.EntityBlueprint.Tool --prerelease
```

To pin the version for a repository, install it as a local tool (`dotnet new tool-manifest`, then
`dotnet tool install Honu.EntityBlueprint.Tool --prerelease`) and run it as
`dotnet honu-blueprint`.

## Example

```yaml
# shop.blueprint.yaml
model: Shop
enums:
  OrderStatus: [New, Paid, Shipped]

entities:
  Customer:
    properties:
      Name:  string(100) index
      Email: string(200)? unique
  Order:
    properties:
      Number: string(20) unique
      Status: OrderStatus
  OrderItem:
    properties:
      Quantity:  int
      UnitPrice: decimal(18,2)

relations:
  - Customer.Orders 1--* Order.Customer
  - Order.Items     1--* OrderItem.Order  owned
```

```powershell
honu-blueprint shop.blueprint.yaml -t ef -o Data/Generated
```

That gives you entities, foreign keys, `IEntityTypeConfiguration` classes with lengths, indexes
and delete behaviour, and a `DbContext`. Switch `-t ef` to `xpo`, `litedb`, `dto` or `mermaid` and the
same blueprint produces the code or the diagram for that target.

## Features

- **One model, several targets:** XPO, EF Core, LiteDB, plain DTOs with `INotifyPropertyChanged` and Mermaid ER diagrams.
- **Mixins** for shared properties, each with a generated interface.
- **Inheritance** with `extends` and `abstract`, stored the natural way for each target.
- **Relations** `1--*`, `*--*`, `0..1`, and `owned` for composition.
- **Deterministic output**, so diffs stay reviewable.
- **Plain Scriban templates:** change a mapping or add a target without recompiling.
- **Errors with line numbers**, reported before any code is written.
- **Ready for AI coding agents:** `--agent-help` prints instructions matching the installed
  version, and `--init-agents` points `AGENTS.md` to them.

## Documentation

- [Getting started](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Getting-Started)
- [Blueprint format](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Blueprint-Format)
- [Targets](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Targets)
- [Writing templates](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Writing-Templates)
- [CLI reference](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/CLI-Reference)

## Status

Preview. The blueprint format may still change before 1.0. Requires .NET 10.

## License

[MIT](https://github.com/honu-dotnet/Honu.EntityBlueprint/blob/main/LICENSE)
