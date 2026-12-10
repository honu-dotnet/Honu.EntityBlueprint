## What this changes

<!-- One or two sentences. What behaviour is different after this PR? -->

Closes #

## Why

<!-- The problem being solved, not a restatement of the diff. If a design was
     considered and dropped, say which and why - that is the part review cannot
     reconstruct from the code. -->

## Compatibility

- [ ] No change for existing models and templates
- [ ] Additive only - new notation, new template members, new checks that only warn
- [ ] **Breaking** - a model that was valid is now rejected, generated code changes for an
      existing model, or a template member was removed or changed in meaning

If breaking, say what users have to change in their models or templates:

| Before | After | Note |
| --- | --- | --- |
|  |  |  |

## Checks

- [ ] `dotnet build Honu.EntityBlueprint.slnx` passes
- [ ] `samples/generate.ps1` was run and the regenerated code is committed - CI fails when
      `samples/` does not match what the templates produce
- [ ] The smoke tests in `samples/` pass (`dotnet run --project samples/Shop.Ef`, `Shop.Xpo`,
      `Shop.LiteDb`, `Shop.Dto`), and the sample model shows the change where it is visible in the output
- [ ] New validation rules come with a clear message and the line number of the problem
- [ ] README and wiki updated if the notation, a target or the CLI changed
