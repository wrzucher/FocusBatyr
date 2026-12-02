# Requirements

What the library guarantees. Each requirement is one test; the test's summary is the ID and the text below,
word for word. Adding or changing a requirement needs the owner's approval.

Words used below:

- **floor** — a level of the scope chain: a type implementing `IFloor` (company, user, case, turn);
- **chain** — the floors from the root to the current leaf; a `Scope` is a handle to one chain;
- **fact** — a value of a record type, its **kind**; facts are written to a floor and never changed;
- **staff member** — a class derived from `Staff` that declares the facts it authors (its **duties**) and,
  if it calls a model, its **role**;
- **duty** — a delegate that computes one kind of fact; its parameters are its inputs;
- **turn** — the lowest floor, opened once per incoming event.

## F. Floors and chains

- **F1.** Opening a floor with the same type and key under the same parent returns the same floor: a fact given
  through one handle is read through the other.
- **F2.** Opening a floor without a key opens the next one under that parent: `turn-01`, `turn-02`, and so on.
- **F3.** A fact given on a floor is read from every floor below it.
- **F4.** When several floors of a chain hold the same kind, the one nearest to the reader wins.
- **F5.** A fact given on a floor is not read from its parent or from a sibling floor.
- **F6.** `At<TFloor>()` returns the chain cut at the nearest floor of that type; a floor type not in the chain
  is an error.
- **F7.** Giving a fact again appends a newer version; reads return the newest, and the older one is still
  reachable by its entry ID.

## S. Streams

- **S1.** A stream type names its floor (`IStream<Case>`): a line said from a turn is written to the case and is
  read by the next turn of the case.
- **S2.** Lines are read back in the order they were said, each with its speaker.
- **S3.** Saying a line into a stream whose floor is not in the chain is an error.

## T. Staff

- **T1.** Staff is registered once, when the store is created; opening floors and turns does not register it
  again.
- **T2.** The author of a computed fact is the staff member that declared its duty, named by its type name.
- **T3.** Two staff members declaring the same kind is an error at store creation that names both.
- **T4.** Two kinds with the same type name in different namespaces is an error at store creation.

## D. Duties

- **D1.** The result type of a duty is the kind of fact it computes; asking for that kind runs the duty.
- **D2.** A required input (`T`) that cannot be read or computed stops the duty: it does not run, and the fact
  is absent.
- **D3.** An optional input (`T?`) that cannot be read or computed arrives as `null`, and the duty runs.
- **D4.** A parameter of the duty's own kind receives the previous version of the fact, or `null` on the first
  computation; it is never computed.
- **D5.** Declaring the own previous version as a required parameter is an error at store creation.
- **D6.** `CancellationToken`, `Scope` and `Projection` parameters are supplied by the library, not read as
  facts.
- **D7.** A duty that returns `null` has nothing to say: no fact is written, and the duty is not run again in
  that turn.
- **D8.** A fact declared per case is computed once and reused by every turn of the case.
- **D9.** A fact declared per turn is computed once per turn and not seen by the next turn.
- **D10.** A computed fact is written to the floor of its duty, not to the floor where it was asked for.
- **D11.** A fact given below the floor of its duty overrides the duty: the duty does not run.
- **D12.** A fact given above the floor of its duty does not override it: the duty computes on its own floor.
- **D13.** A duty whose floor is not in the chain is not run; the kind is only read from the chain.
- **D14.** A duty that returns a task is awaited, and the task's result is the fact.
- **D15.** An exception thrown by a duty arrives as `FactException` naming the author and the kind, with the
  original exception inside.
- **D16.** Two duties that need each other's facts fail with an error naming the kind, instead of hanging.
- **D17.** A computed fact's entry records its author, its source (`From`), the entries it was computed from
  and the time.

## H. Hidden versions

- **H1.** When a duty asked in a turn has nothing to say, the previous version on its floor is hidden for the
  rest of that turn.
- **H2.** When a duty asked in a turn lacks a required input, the previous version is hidden; if the input
  appears later in the same turn, asking again runs the duty.

## A. Staleness and confirmation

- **A1.** A fact without staleness rules stays fresh on its floor until it is replaced.
- **A2.** A fact declared `StaleAfter(period)` is recomputed when asked for after that period, measured by the
  store's `TimeProvider`.
- **A3.** A fact declared `StaleWhen<T>()` is recomputed when a fact of kind `T` was written after it was last
  computed or confirmed.
- **A4.** A fact declared `StaleWhen<TStream>()` is recomputed when a line was said into the stream after it was
  last computed or confirmed.
- **A5.** A fact declared `StaleWhen<TStream>(speaker)` is recomputed only after lines of that speaker.
- **A6.** Staleness looks for newer entries on the fact's floor and above, so every turn sees the same
  freshness; a trigger kind that lives below the fact's floor is an error that names both kinds and floors.
- **A7.** Freshness of a fact is checked at most once per turn.
- **A8.** A stale fact with `ConfirmWith` is checked first; when the check confirms it, a confirmation entry with
  author and time is written, the value stays, and the duty does not run.
- **A9.** When the check does not confirm, the duty runs and receives the previous version.
- **A10.** A confirmation is not a newer fact: a fact stale when the confirmed kind changes stays fresh.
- **A11.** A confirmation check that takes a `Projection` is an error at store creation: only code confirms.

## Q. Asked facts

- **Q1.** A fact declared with `Asked` runs only through `AskAsync<T>()`; `GetAsync`, `EnsureAsync` and
  `ComputeAllAsync` only read its latest version.
- **Q2.** Every `AskAsync<T>()` runs the duty and appends a new version.

## M. Execution modes

- **M1.** `ComputeAllAsync` computes every duty whose floor is in the chain, except asked facts.
- **M2.** `EnsureAsync(names)` computes only the named kinds and their inputs, and returns the names it cannot
  compute: unknown kinds and asked facts.
- **M3.** `GetAsync<T>()` computes the fact and its inputs on demand and returns it, or `null` when it cannot be
  computed.
- **M4.** `DeclaredKindNames` lists the kinds that compute themselves and leaves out asked facts.
- **M5.** `Entry<T>()` returns the newest visible entry of the kind without computing anything.

## L. Roles and lenses

- **L1.** A duty with a `Projection` parameter receives what its author's role sees on this chain at that moment.
- **L2.** A role sees a fact only through a lens declared for its kind.
- **L3.** The same fact is shown to two roles in the words of each role's lens.
- **L4.** A lens never computes: it shows only facts already in the chain.
- **L5.** A lens shows the newest visible version, including a stale one nobody asked for in this turn, and
  never a hidden one.
- **L6.** A lens that renders empty text shows nothing for that fact.
- **L7.** `LensInInstruction` puts the card into the instruction part of the projection instead of the context.
- **L8.** A stream lens shows each line with its speaker's position: counterpart, self or nearby; lines of a
  hidden speaker are left out; speakers not named take the `Others` position, hidden by default.
- **L9.** Kinds with a lens but no fact, and streams with no lines, are listed in the projection as absent.
- **L10.** The projection lists the answer fields: the public properties of the kind being computed, each with
  the description given by `Field`.
- **L11.** An answer property without a `Field` description, or a description for a property the kind does not
  have, is an error at store creation.

## E. Episodes

- **E1.** When a duty receives a projection, the store records an episode: the role, its source and
  instruction, and each shown fact with the words it was shown in; the computed fact links to the episode.
- **E2.** `FormatDecisionTree(entry)` prints the entry, the entries it was computed from down to the givens,
  what each role was shown, and who confirmed what and when.

## C. Staff check

- **C1.** `Check(given)` without running anything names every required input of a duty or a confirmation check
  that no staff member computes and that is not in `given`.
- **C2.** `Check` names every staff member whose duty takes a `Projection` but that describes no role.
- **C3.** `Check` names every cycle of duties that need each other.
- **C4.** `Check` returns nothing when every required input is computed or given.
