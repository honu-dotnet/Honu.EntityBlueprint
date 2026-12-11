# Working with a Honu.EntityBlueprint domain model

Instructions for an AI coding agent. They match the installed version of `honu-blueprint`.

The domain model of this project is a **blueprint**: one YAML file, usually `*.blueprint.yaml`
(older ones `*.model.yaml`). `honu-blueprint` generates C# `partial` classes (XPO, EF Core,
LiteDB, DTOs) and Mermaid ER diagrams from it. The blueprint is the source of truth; the generated
code is a build output that happens to be committed.

## Rules

1. **Change the model in the blueprint, never in generated files.** Generated code is in
   `*.g.*` files (`Order.g.cs`, `Enums.g.cs`, `ShopDbContext.g.cs`...), and Mermaid diagrams in
   `<Model>.md` / `<Model>.<Entity>.md`. They are overwritten on the next run, and `*.g.*` files
   the model no longer produces are deleted. To add or change an entity, property, relation,
   index or enum, edit the blueprint and regenerate.
2. **Hand-written code goes in the other half of the partial class**: a separate file (for example
   `Order.cs`) with `public partial class Order` in the same namespace. EF Core also offers
   `partial void ConfigurePartial(EntityTypeBuilder<T> b)` on `<Entity>Configuration` and
   `partial void OnModelCreatingPartial(ModelBuilder modelBuilder)` on the DbContext.
3. **Validate after every edit** with `honu-blueprint <blueprint> --check` and fix every error
   before generating. Errors look like `shop.blueprint.yaml(12): error: ...` and carry the line.
4. **Regenerate with the project's own command.** Look for it in scripts (`*.ps1`, `*.sh`), build
   targets, `AGENTS.md` or the README, and reuse its targets (`-t`) and output folders (`-o`)
   exactly. Do not guess an output folder: generated files in a wrong place duplicate types, and
   every `*.g.*` file under `-o` (subfolders included) that the run does not produce is deleted.
5. **Build the project** after regenerating; the compiler finds hand-written code that no longer
   fits the model (a renamed property, a removed navigation).
6. If the tool is installed as a local tool (`.config/dotnet-tools.json` or `dotnet-tools.json`
   lists `honu.entityblueprint.tool`), run it as `dotnet honu-blueprint`.
7. A database schema change is not part of generation. With EF Core, add a migration the way the
   project already does it, and only when the user asks for it.

## Commands

```
honu-blueprint <blueprint.yaml> --check                       validate only
honu-blueprint <blueprint.yaml> -t <target> -o <folder>       generate (-t repeatable)
honu-blueprint <blueprint.yaml> -t mermaid -o <folder> --focus <Entity> --depth <n>
honu-blueprint --list                                         built-in targets
```

Targets: `xpo`, `ef`, `litedb`, `dto`, `mermaid`, or a path to a folder of Scriban templates.
Exit codes: 0 success, 1 model or template error, 2 wrong command line.

To understand a large model, read the blueprint itself; it is short. For the neighbourhood of one
entity, generate a diagram into a scratch folder:
`honu-blueprint m.blueprint.yaml -t mermaid -o <temp folder> --focus Order --depth 2`.

## Blueprint format

```yaml
model: Shop                 # model name: DbContext, LiteDB helper class, diagram title
namespace: Shop.Domain      # default namespace; a target can override it
idType: int                 # int | long | guid; every entity gets an "Id" key automatically

targets:                    # per-target options
  ef:     { namespace: Shop.Data.Ef, context: ShopDbContext }
  xpo:    { namespace: Shop.Data.Xpo, baseClass: XPCustomObject }
  litedb: { namespace: Shop.Data.LiteDb, database: ShopLiteDb }
  dto:    { namespace: Shop.Client, baseClass: ObservableDto }

enums:
  OrderStatus: [New, Paid, Shipped, Cancelled]

mixins:                     # shared properties, no table of their own
  Auditable:
    CreatedAt:  datetime
    ModifiedAt: datetime?

entities:
  Order:
    plural: Orders          # optional; otherwise an English heuristic
    includes: [Auditable]   # optional; mixins
    properties:
      Number: string(20) unique
      Status: OrderStatus
      Note:   string(500)?
      Price:                # long form, for hints
        type: decimal(18,2)
        ef: { column: ListPrice }
    ef: { table: tblOrder } # entity hint
  Payment:
    abstract: true
    properties:
      Amount: decimal(18,2)
  CardPayment:
    extends: Payment
    properties:
      CardLast4: string(4)

relations:
  - Customer.Orders   1--* Order.Customer
  - Order.Items       1--* OrderItem.Order  owned
  - OrderItem.Product *--1 Product
  - Order.Payments    1--* Payment.Order
  - { rel: "Order.ShippingAddress *--0..1 Address", ef: { onDelete: NoAction } }
```

Unknown keys are errors, so a typo never passes silently.

### Properties

Short form `Name: type(args)? flags`; long form a mapping with `type`, `unique: true`,
`index: true` and target hints.

| Type | Arguments | C# |
|---|---|---|
| `string` | `(100)` max length; `(max)` or none = unlimited | `string` |
| `decimal` | `(18,2)` precision, scale | `decimal` |
| `int`, `long`, `double`, `bool` | - | same |
| `guid` | - | `Guid` |
| `bytes` | - | `byte[]` |
| `datetime`, `date` | - | `DateTime` |
| enum name | - | the enum |

- Without `?` a property is required (NOT NULL), strings included. `?` makes it nullable.
- Flags: `unique`, `index`.
- Never declare `Id`; it is generated. Never declare foreign key properties such as
  `CustomerId`; relations generate them, and a property with that name is a collision error.

### Relations

`Entity.navigation  multiplicity--multiplicity  Entity.navigation  [owned]`

Multiplicities `1`, `0..1`, `*` are written next to the entity they describe:
`Customer.Orders 1--* Order.Customer` means an order has exactly one customer, a customer has
many orders.

| Notation | Meaning |
|---|---|
| `1--*` | one-to-many, required foreign key on the `*` side |
| `0..1--*` | one-to-many, optional foreign key |
| `*--1`, `*--0..1` | the same written from the other side |
| `1--1`, `1--0..1` | one-to-one; the **right** side holds the foreign key |
| `*--*` | many-to-many; both navigations required |
| `owned` | composition: the left side owns the right side |

- Unidirectional: leave out the navigation on the principal side
  (`OrderItem.Product *--1 Product`). The foreign-key side always needs a navigation.
- Many-to-many with attributes (a date, a role): a link entity with two one-to-many relations.
- Long form: `{ rel: "...", name: AssociationName, owned: true, ef: { onDelete: Cascade } }`.

### Choosing a construct

- **`owned`** when the child has no life of its own and is deleted with its parent (order lines,
  addresses of a customer). An owned entity may reference others, but nothing else may reference
  it, it cannot be in a many-to-many relation and cannot take part in inheritance. In LiteDB it is
  embedded in the owner's document.
- **Mixin** (`includes`) for the same columns on unrelated entities (audit fields, soft delete,
  tenant id). Each C# target generates an interface `I<Mixin>` that the entities implement. A
  mixin has no `Id`, relations or hints, and cannot be the target of a relation.
- **Inheritance** (`extends`, `abstract`) when relations or queries must address a common base
  type. A derived entity must not redeclare an inherited property. EF Core stores the hierarchy in
  one table (derived columns become nullable), XPO in a table per class, LiteDB in the root's
  collection.
- **Hints** (`ef:`, `xpo:`, `litedb:` keys) only for target-specific exceptions: `table`,
  `column`, `collection`, `field`, `onDelete`. Keep the model itself neutral.

## Making changes safely

- **Renaming** an entity, property or navigation renames the generated member and, for EF Core,
  the column or table. Update hand-written code, and mention to the user that existing data needs
  a migration or a `column`/`table` hint keeping the old name.
- **Deleting** an entity removes its generated files on the next run; delete or update the
  hand-written partial file of that entity yourself.
- Keep the blueprint's existing style: alignment of values, order of sections, short form where
  it suffices.
- After the change: `--check`, regenerate, build, and show the user the blueprint diff. It is
  the part worth reviewing; the generated code follows from it deterministically.

Full documentation: https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki
