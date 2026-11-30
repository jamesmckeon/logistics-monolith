# Test Conventions

Conventions for the tests in this repo. These are binding when Claude writes, edits, or
reviews tests.

- **C# unit and integration tests:** NUnit 4 + Moq, targeting .NET 10. Everything from
  "Test class" to its quick checklist.
- **Web app tests** (`src/web`): Vitest + React Testing Library. See
  [Web app tests](#web-app-tests).

---

## Test class

- **Always `sealed`.** No test class is meant to be inherited from.
- **Always carries a category** — exactly one of `[Category("Unit")]` or
  `[Category("Integration")]` on the class. This lets suites be filtered by
  `--filter "Category=Unit"`.

```csharp
[Category("Unit")]
public sealed class MoneyTests
{
    // ...
}
```

---

## Namespace

- The test file's namespace **mirrors the SUT's namespace**, differing only by the
  `.Tests` segment at the project boundary. Everything after it must match.

```csharp
// SUT:  namespace Throughline.Modules.Ordering.Domain.Pricing;   (Money)
// Test: namespace Throughline.Modules.Ordering.Domain.Tests.Pricing;   (MoneyTests)
```

The trailing sub-namespace (`.Pricing`) is identical on both sides — only `.Domain` gains
`.Tests` because the test lives in the `*.Domain.Tests` project.

---

## Naming

- Test method names follow **`MethodUnderTest_Condition_ExpectedResult`**.
  - `MethodUnderTest` — the member being exercised.
  - `Condition` — the state/input that distinguishes this case.
  - `ExpectedResult` — the observable outcome.
- Names **must not exceed 100 characters.** If a name wants to be longer, the case is
  probably doing too much — split it, or tighten the condition/result phrasing.

```csharp
FromRate_Integer_ReturnsExpected
Charge_WhenIdempotencyKeyReused_DoesNotDoubleCharge
```

---

## Structure

- **Arrange / Act / Assert.** Keep the three phases visually distinct by separating them
  with a blank line. **Do not label them with `// Arrange`, `// Act`, `// Assert`
  comments** — the blank lines carry the structure.
- **When a method has more than 2 tests, wrap them in a `#region` named after the method
  under test** (see `MoneyTests.cs`). Methods with 2 or fewer tests need no region.
- **One logical behavior per test.** Parameterize input variations with `[TestCase]` /
  `[TestCaseSource]` rather than looping or branching inside a test.
- **No conditionals or loops in test bodies** that determine what is asserted — a test
  should have one deterministic path.

---

## System under test (SUT)

- The SUT is a **private `_sut` field**, constructed in a `[SetUp]` method (or field
  initializer) so every test starts from a fresh instance.
- **Exception:** if construction genuinely varies per test (different constructor
  arguments are the thing under test, or the type can't be built once up front), build
  the SUT locally in each test instead. Prefer `_sut` whenever the constructor is stable.

```csharp
[Category("Unit")]
public sealed class OrderEstimateServiceTests
{
    private Mock<IRateProvider> _rateProvider = null!;
    private OrderEstimateService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _rateProvider = new Mock<IRateProvider>(MockBehavior.Strict);
        _sut = new OrderEstimateService(_rateProvider.Object);
    }
}
```

---

## Mocking (Moq)

- Use **Moq** for all mocking.
- **`It.IsAny<T>()` is reserved for exceptional circumstances.** Verifying the *identity*
  of arguments passed to a dependency is a core purpose of these tests — assert on the
  actual expected value, or use `It.Is<T>(x => ...)` to pin the argument. A test that
  waves through inputs with `It.IsAny` proves almost nothing about the collaboration.
- Prefer `MockBehavior.Strict` so unexpected interactions fail loudly, unless a test
  specifically needs loose behavior.

```csharp
// Good — pins the argument identity
_rateProvider.Verify(p => p.GetRate(expectedLane), Times.Once);

// Avoid — proves nothing about which lane was requested
_rateProvider.Verify(p => p.GetRate(It.IsAny<Lane>()), Times.Once);
```

---

## Arrangement — no overridden defaults

- **`[SetUp]` constructs the mocks and the `_sut` — nothing else.** Do **not** put a
  default mock setup (or a shared default input, e.g. default command items) in `[SetUp]`
  that some tests then override.
- **If any test needs a different setup for a given mock than another test does, every
  test sets that mock up explicitly.** A default that some tests silently override hides
  what is actually in effect for a given test — the reader can't see the real arrangement
  without cross-referencing `[SetUp]`. Each test should be self-contained.
- Keep reusable **data** as `static readonly` fields (valid building blocks), but **wire
  it per test** — small helpers each test calls, and inputs passed per test.
- **A helper that sets up a dependency is named `SetupX(...)`**, for what it sets up:
  `SetupPickFees(…)`, `SetupFetchFailure(…)`. Don't name helpers `GivenX(...)`.

```csharp
// Good — each test declares its own world; SetUp only builds mocks + _sut
SetupPickFees(Sku1PickFee, Sku2PickFee);
SetupZones(Zone);

// Avoid — a SetUp default that half the tests override; the effective state is non-local
```

---

## Assertions

- Use **`Assert.That` (constraint syntax)** — not the classic `Assert.AreEqual` family.
- Wrap multiple related assertions in **`Assert.Multiple`** so a failure reports every
  broken expectation at once, not just the first.

```csharp
Assert.Multiple(() =>
{
    Assert.That(estimate.Total.Value, Is.EqualTo(expectedTotal));
    Assert.That(estimate.Currency, Is.EqualTo("USD"));
    Assert.That(estimate.Items, Has.Count.EqualTo(2));
});
```

---

## Quick checklist

- [ ] Class is `sealed` with `[Category("Unit")]` or `[Category("Integration")]`
- [ ] Method name is `MethodUnderTest_Condition_ExpectedResult`, ≤ 100 chars
- [ ] AAA phases separated by blank lines; no `// Arrange` / `// Act` / `// Assert` comments
- [ ] SUT is a private `_sut` (unless construction forbids it)
- [ ] `[SetUp]` builds only mocks + `_sut`; no default setup that tests override
- [ ] Moq used; `It.IsAny` only where argument identity genuinely doesn't matter
- [ ] `Assert.That` throughout; grouped assertions inside `Assert.Multiple`

---

## Web app tests

Tests for the web app in `src/web`. Stack: **Vitest** with jsdom, **React Testing Library**,
**user-event** and **jest-dom**. `npm test` runs them all; Validate Merge runs it on every pull
request.

### Files and names

- **A test file sits beside the file it tests**, named after it: `api.ts` → `api.test.ts`,
  `AddSkuScreen.tsx` → `AddSkuScreen.test.tsx`.
- **`describe` names the component or function under test; `it` says what happens, as a
  sentence.** Name a screen's test for what the person sees or does, not for how the code does it.

```ts
describe('AddSkuScreen', () => {
  it('chooses the owner already when there is only one', async () => { /* … */ })
})
```

### Structure

- **Arrange / Act / Assert, separated by blank lines**, with no `// Arrange` comments, as for C#.
- **One behaviour per test.** Variations of one behaviour use `it.each`.
- **No conditionals or loops in a test body** that decide what's asserted.
- **Several `expect`s are fine when together they describe one outcome**, such as a page's title,
  its message and what it no longer shows.

### Arrangement

- **Each test arranges its own world by calling small helpers.** `beforeEach` sets up nothing a
  test depends on; `src/testing/setup.ts` only cleans up after each test.
- **A helper that sets up a dependency is named `setupX(...)`**, for what it sets up:
  `setupFetchResponse(…)`, `setupFetchFailure(…)`, `setupGetOwners(…)`. **A helper that puts the
  person in a state is a plain verb:** `signIn(…)`. Don't name helpers `givenX(...)`.
- **A helper returns the mocks a test checks**, such as `const { loginRedirect } = signIn(account)`.
- Reusable **data** is a `const` at the top of the file (an owner, an account), passed to helpers
  per test.

### Rendering and finding things

- **Render through `src/testing/render`**, which wraps the component in `FluentProvider` with
  Throughline's theme and a `QueryClientProvider`, as the app does. Each render gets a fresh
  `QueryClient`, with the app's settings, so nothing one test loaded is cached for the next.
- **Find elements as the person does:** by role and accessible name (`getByRole('button',
  { name: 'Try again' })`) or by the exact text on the screen. Not by class, test ID or
  component internals.
- **Use the screen's exact wording** from the design or the API in assertions, so a test fails if
  the wording drifts.
- `findBy…` waits for something that appears after a call; `queryBy…` checks that something
  isn't there.
- **Interact through `userEvent`**, not `fireEvent`, so clicks and typing behave as in a browser.

### Mocking

- **Mock a module with `vi.mock`**: `@azure/msal-react`, or the screen's API module
  (`masterDataApi`). Set what it returns in a `setupX` helper with `vi.mocked(…)`.
- **Give `vi.mock` a factory for a module that reads the environment's settings**
  (`vi.mock('./masterDataApi', () => ({ getOwners: vi.fn() }))`). Without one, Vitest loads the
  real module to copy its shape, and `src/config/env.ts` throws because tests have no `.env`. A
  test that needs a real export from such a module, such as `ApiError`, mocks
  `src/config/env` itself instead.
- **Replace `fetch` with `vi.stubGlobal`**, and undo it with `vi.unstubAllGlobals()` in
  `afterEach`.
- **Pin the arguments a test cares about:** `toHaveBeenCalledExactlyOnceWith(expected)`.
  `expect.objectContaining` is for when part of an argument can't be known, such as the abort
  signal `fetch` is given; `expect.anything()` is reserved for exceptional cases, as `It.IsAny` is
  for C#.

### Web quick checklist

- [ ] Test file beside the file it tests, named `<file>.test.ts(x)`
- [ ] `describe` names the unit; `it` is a sentence saying what happens
- [ ] AAA phases separated by blank lines; no phase comments
- [ ] Each test calls its own helpers; `setupX` for dependencies, verbs for the person's state
- [ ] Rendered through `src/testing/render`; elements found by role or visible text
- [ ] Interactions through `userEvent`
- [ ] `vi.mock` with a factory for modules that read settings; `fetch` stubbed and unstubbed
- [ ] Arguments pinned with `toHaveBeenCalledExactlyOnceWith`; `expect.anything()` only when it can't be pinned
