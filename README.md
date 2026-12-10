# Honu.EntityBlueprint

[![NuGet](https://img.shields.io/nuget/vpre/Honu.EntityBlueprint.Tool.svg)](https://www.nuget.org/packages/Honu.EntityBlueprint.Tool/)
[![Downloads](https://img.shields.io/nuget/dt/Honu.EntityBlueprint.Tool.svg)](https://www.nuget.org/packages/Honu.EntityBlueprint.Tool/)

**Describe your domain model once. Generate XPO, Entity Framework Core and LiteDB code, and an ER
diagram, from it.**

You write entities and relations in a **blueprint**, a compact YAML file. The `honu-blueprint`
command turns it into `partial` classes for the persistence layer you use. Your own code lives in
the other half of each class and is never overwritten.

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
and delete behaviour, and a `DbContext`. Switch `-t ef` to `xpo`, `litedb` or `mermaid` and the
same blueprint produces the code or the diagram for that target.

## Names

| Name | What it is |
|---|---|
| **Honu.EntityBlueprint** | The project, and the library that loads and validates blueprints. |
| **Honu.EntityBlueprint.Tool** | The NuGet package you install. |
| **`honu-blueprint`** | The command that package installs. |
| **blueprint** | Your domain model: one YAML file, by convention `*.blueprint.yaml`. |

## Why

- **One model, several targets.** Maintain two persistence layers, or migrate between them,
  without rewriting the model.
- **Shared properties without copy-paste.** A mixin such as `Auditable: { CreatedAt: datetime }`
  is included by any entity with `includes: [Auditable]`. Each of them gets the properties and
  implements the generated `IAuditable` interface, so common logic is written once
  ([more](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Model-Format#mixins)).
- **Inheritance.** `extends: Payment` and `abstract: true` give a real class hierarchy with
  relations to the base type. Each target stores it its own natural way: one table with a
  discriminator in EF Core, a table per class in XPO, the base collection with `_type` in LiteDB
  ([more](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Model-Format#inheritance)).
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

Install the tool from [nuget.org](https://www.nuget.org/packages/Honu.EntityBlueprint.Tool/) and
run it on your blueprint:

```powershell
dotnet tool install --global Honu.EntityBlueprint.Tool --prerelease
honu-blueprint shop.blueprint.yaml -t ef -o Data/Generated
```

To pin the version for a whole repository, install it as a local tool instead
(`dotnet new tool-manifest`, then `dotnet tool install Honu.EntityBlueprint.Tool --prerelease`)
and run it as `dotnet honu-blueprint`.

### Building from source

```powershell
dotnet pack src/Honu.EntityBlueprint.Tool -o nupkg
dotnet tool update --local Honu.EntityBlueprint.Tool --add-source ./nupkg --prerelease
dotnet honu-blueprint samples/shop.blueprint.yaml -t ef -o out
```

`dotnet tool update` installs the tool into the repository's `dotnet-tools.json` the first time
and moves it to the freshly packed version after that.

The generated code is verified by smoke tests in `samples/` that run it against SQLite (XPO, EF
Core) and LiteDB.

## Versioning

Versions come from git tags, see `targets/version.targets`. The tag decides what a release is:

| Tag / state on `main`               | Version                | Release |
|-------------------------------------|------------------------|---------|
| tag `v0.1.0-preview.1`              | `0.1.0-preview.1`      | preview |
| N commits after `v0.1.0-preview.1`  | `0.1.0-preview.1.N`    | snapshot |
| tag `v0.1.0`                        | `0.1.0`                | stable  |
| N commits after `v0.1.0`            | `0.1.1-dev.N`          | snapshot |

- A tag without a label (`v1.0.0`) is a stable release. A tag with a label
  (`v1.0.0-preview.1`, `v1.0.0-rc.1`) is a prerelease of that version.
- A new line (0.2, 1.0) starts with its first preview tag, e.g. `v1.0.0-preview.1`. Until then,
  builds after a stable release target the next patch.
- To promote a preview to stable, tag the same commit with `v1.0.0`; the tag build reads the
  version from the tag that triggered it.
- Other branches get `<major>.<minor>.<patch>.<1000 + commits>-<branch>.<commit>`, which never
  collides with an official build.

## Documentation

Full documentation lives in the [project wiki](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki):

- [Getting started](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Getting-Started)
- [Blueprint format](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Blueprint-Format)
- [Targets](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Targets)
- [Writing templates](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Writing-Templates)
- [CLI reference](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/CLI-Reference)

## Status

Preview. The blueprint format may still change before 1.0. Requires .NET 10.

Versions up to `0.1.0` installed the command as `honu-ear`. Only the name changed: update it in
your scripts, and in a repository with a local tool run
`dotnet tool update Honu.EntityBlueprint.Tool --prerelease`. Existing `*.model.yaml` files work as
they are; renaming them to `*.blueprint.yaml` is optional.

## License

[MIT](LICENSE)
