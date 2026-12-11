namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// <c>--focus Order --depth 1</c>: cuts the model down to one entity and its neighbourhood, for a
/// diagram of the part of a large model that matters.
/// </summary>
static class ModelFocus
{
    /// <summary>
    /// Keeps only entities at most <paramref name="depth"/> relation hops away from <paramref name="name"/>,
    /// and the relations and navigations between them.
    /// </summary>
    /// <returns>False when the model has no entity <paramref name="name"/>.</returns>
    public static bool Apply(ModelDef model, string name, int depth)
    {
        var start = model.FindEntity(name);
        if (start == null)
        {
            return false;
        }

        var keep = Neighbourhood(model, start, depth);
        model.Entities.RemoveAll(e => !keep.Contains(e));
        model.Relations.RemoveAll(r => !keep.Contains(r.Principal) || !keep.Contains(r.Dependent));
        foreach (var entity in model.Entities)
        {
            entity.Navigations.RemoveAll(n => !keep.Contains(n.Target));
        }

        return true;
    }

    // Breadth-first search over relations and inheritance (base <-> derived), in both directions.
    static HashSet<EntityDef> Neighbourhood(ModelDef model, EntityDef start, int depth)
    {
        var links = model.Relations.Select(r => (r.Principal, r.Dependent))
            .Concat(model.Entities.Where(e => e.Base != null).Select(e => (Principal: e.Base!, Dependent: e)))
            .ToList();

        var found = new HashSet<EntityDef> { start };
        var frontier = new List<EntityDef> { start };
        for (int hop = 0; hop < depth; hop++)
        {
            var next = new List<EntityDef>();
            foreach (var (a, b) in links)
            {
                foreach (var (from, to) in new[] { (a, b), (b, a) })
                {
                    if (frontier.Contains(from) && found.Add(to))
                    {
                        next.Add(to);
                    }
                }
            }

            frontier = next;
        }
        return found;
    }
}
