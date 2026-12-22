# FocusBatyr development rules

This repository is public. Commits, tests, examples and documents must not contain work data, people's names,
email addresses, tokens, or names and code from private repositories. Examples use fictional domains.

- Everything is in English: code, comments, tests, documents.
- [docs/main-vision.md](docs/main-vision.md) is written by the product owner only, by hand, in Russian. Never edit it,
  not even its formatting and not even when asked. This rule comes before all others.
- .NET 10, `Nullable` enabled, warnings as errors. Delivery requires passing `dotnet build` and `dotnet test`.
- The library depends on the .NET base library and `Microsoft.Extensions.DependencyInjection.Abstractions` only.
  No model client, no template engine, no storage, no DI container inside.
- Choose the simplest option. No guards, caches or locks "just in case"; add them when a requirement needs them.
- The public API is in [README.md](README.md) and [docs/requirements.md](docs/requirements.md). A new or changed
  public type or member is shown to the owner first.
- Comments say what the code does not. Do not restate the code in words.
- One task means one branch and one pull request.

## Tests are requirements

[docs/requirements.md](docs/requirements.md) is the contract. Each requirement there is one test, and each test
is one requirement. A test without a requirement is not merged; a new requirement goes to that file first and
is approved by the owner.

- The test's `<summary>` is the requirement's ID and text, word for word.
- The method name says the requirement in words.
- `[Requirement<T>(nameof(T.Member))]` from `ControlBatyr.Requirements` links the test to the public member
  it is about.
- The body reads as a story: Arrange, Act, Assert, with short comments in the words of the example domain.
- Tests use the real store, floors, providers and projections, registered in a real
  `Microsoft.Extensions.DependencyInjection` container. No mocks of the library itself; fakes only for the outside
  world (a model, a warehouse).

```csharp
/// <summary>P9. A computed fact is written to its kind's declared home floor (`[LivesOn<TFloor>]`): a `Case` fact
/// is computed once and reused by subsequent turns, while a `Turn` fact lives only on that turn.</summary>
[Fact]
[Requirement<Scope>(nameof(Scope.ResolveAsync))]
public async Task Case_fact_is_computed_once_per_case()
{
    // A deal with an assessor that counts its own calls.
    ...
    // Two turns of the same deal ask for the stage.
    ...
    // The stage was assessed once.
    ...
}
```
