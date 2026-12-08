# Honu.EntityBlueprint

**Describe your domain model once. Generate XPO, Entity Framework Core and LiteDB code, and an ER
diagram, from it.**

You write entities and relations in a compact YAML notation. `honu-ear` turns that into `partial`
classes for the persistence layer you use. Your own code lives in the other half of each class
and is never overwritten.

```yaml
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
dotnet honu-ear shop.model.yaml -t ef -o Data/Generated
```

That gives you entities, foreign keys, `IEntityTypeConfiguration` classes with lengths, indexes
and delete behaviour, and a `DbContext`. Switch `-t ef` to `xpo`, `litedb` or `mermaid` and the
same model produces the code or the diagram for that target.

## Why

- **One model, several targets.** Maintain two persistence layers, or migrate between them,
  without rewriting the model.
- **Relations the way you draw them.** `1--*`, `*--*`, `0..1`, and `owned` for composition, which
  maps to aggregation in XPO, cascade delete in EF Core and embedded documents in LiteDB.
- **Deterministic.** The same model always produces the same code, so diffs stay reviewable. Let
  an AI assistant edit the model; the generator never guesses.
- **Your rules.** Generation rules are plain Scriban templates. Change a mapping or add a target
  (Dapper, TypeScript types…) without recompiling anything.
- **Diagrams on demand.** A Mermaid ER diagram of the whole model, or just the neighbourhood of one
  entity, for whoever wants to see it.
- **Errors with line numbers.** Typos, unknown types and inconsistent relations are reported
  before any code is written.

## Get started

```powershell
dotnet pack src/Honu.EntityBlueprint.Tool -o nupkg
dotnet tool update --local Honu.EntityBlueprint.Tool --add-source ./nupkg --prerelease
dotnet honu-ear samples/shop.model.yaml -t ef -o out
```

`dotnet tool update` installs the tool into the repository's `dotnet-tools.json` the first time
and moves it to the freshly packed version after that.

The generated code is verified by smoke tests in `samples/` that run it against SQLite (XPO, EF
Core) and LiteDB.

## Versioning

Versions come from git tags (`v<major>.<minor>.<patch>`), see `targets/version.targets`:

- A tag with patch 0, such as `v0.1.0`, opens a development line. Builds on `main` are previews:
  `0.1.0-preview.<commits since the tag>`.
- A tag with patch above 0, such as `v0.1.1`, is a stable release; the build of that exact commit
  is `0.1.1`.
- Other branches get `<major>.<minor>.<patch>.<1000 + commits>-<branch>.<commit>`, which never
  collides with an official build.

## Documentation

Full documentation lives in the [project wiki](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki):

- [Getting started](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Getting-Started)
- [Model format](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Model-Format)
- [Targets](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Targets)
- [Writing templates](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Writing-Templates)
- [CLI reference](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/CLI-Reference)

## Status

Prototype. Requires .NET 10. `DevExpress.Xpo` from nuget.org shows the DX1001 evaluation warning
without a DevExpress license key.
