# Honu.EntityBlueprint

Loads and validates **blueprints**, domain models written in YAML, into an object model that code
generation templates can work with.

This is the library behind the `honu-blueprint` command. To generate code from a blueprint, you
want the [Honu.EntityBlueprint.Tool](https://www.nuget.org/packages/Honu.EntityBlueprint.Tool/)
package instead. Use this one when you build your own generator, analyzer or tooling on top of the
blueprint format.

## Usage

```csharp
using Honu.EntityBlueprint;

var loader = new ModelLoader();
ModelDef? model = loader.Load("shop.blueprint.yaml");

foreach (var d in loader.Diagnostics.OrderBy(d => d.Line))
    Console.Error.WriteLine($"shop.blueprint.yaml({d.Line}): {d.Severity}: {d.Message}");

if (model is null || loader.Errors.Any())
    return 1;

foreach (var entity in model.Entities)
    Console.WriteLine(entity.Name);
```

`ModelLoader.Load` reads the file in three passes: the sections (model settings, enums, mixins,
entities with their properties), then property types, mixins and relations, and finally
`ModelValidator`. Problems are collected in `Diagnostics` with line numbers instead of being
thrown, so one run reports all of them.

The result is a resolved, target-neutral model:

| Type | What it is |
|---|---|
| `ModelDef` | The whole blueprint: name, namespace, id type, enums, mixins, entities, relations. |
| `EntityDef` | An entity with its properties, base type, included mixins and navigations. |
| `PropertyDef` | A property with its type, length, precision, nullability and index. |
| `RelationDef`, `NavDef` | A relation and its navigation on each side. |
| `EnumDef`, `MixinDef` | Enums and shared property sets. |
| `ModelDiagnostic` | An error or warning with its line in the blueprint. |

Templates rendered with [Scriban](https://github.com/scriban/scriban) see these objects with
snake_case member names, e.g. `EntityDef.IsOwned` is `entity.is_owned`.

## Documentation

- [Blueprint format](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Blueprint-Format)
- [Writing templates](https://github.com/honu-dotnet/Honu.EntityBlueprint/wiki/Writing-Templates)

## License

[MIT](https://github.com/honu-dotnet/Honu.EntityBlueprint/blob/main/LICENSE)
