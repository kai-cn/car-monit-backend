# Language-neutral behavior contracts

This directory contains implementation-independent security and compatibility contracts shared by Java, Python, C#, Rust, and future implementations.

## Contract format

- `schema/behavior-contract.schema.json` defines the common envelope.
- `security/*.v1.json` contains versioned input/output vectors.
- Each case describes observable inputs and expected decisions; it does not prescribe framework classes, SQL formatting, exception types, or internal call structure.
- An implementation adapter maps its native objects and errors to the contract's normalized vocabulary.

## Normalization rules

### DataScope

Normalize a query decision to one of:

- `unrestricted`: an authenticated principal explicitly has the all-data grant, or the caller is an administrator.
- `filtered`: a non-empty predicate AST limits the rows.
- `deny_all`: no usable authorization grant exists, or a self-only grant cannot be expressed safely.

A request-supplied SQL fragment is never a trusted predicate. The adapter must discard it before calculating a new predicate. Predicate ASTs use field/operator/value nodes and boolean groups; adapters may render them as SQL, ORM expressions, or query-builder predicates.

### Quartz invocation

Normalize a task target to a registered bean or a trusted task-class identifier. Invocation is allowed only for a public instance method on an approved task. Untrusted class identifiers, private methods, static methods, and unknown beans are rejected before side effects occur.

The fixture uses logical identifiers such as `trusted-task.RyTask`; each runtime maps that identifier to its own package/module path.

### Generator output

Normalize the destination to an absolute path and require that its resolved physical path remains below the configured allowed root. This check includes template-derived path components and existing symbolic links. A blank/default output path resolves below `<allowed-root>/src`.

## Adapter requirements

1. Read fixtures as data; do not duplicate expected values in a second hand-maintained table.
2. Execute each case against the real service/policy function with only external dependencies replaced.
3. Normalize native outcomes into the contract vocabulary.
4. Preserve the case ID in test names and failure output.
5. Run the same fixtures against every implementation in the migration matrix.
6. Do not mark a case as skipped merely because the implementation has different internals; adapt the behavior instead.

## Versioning

- Patch: clarification without changing expected behavior.
- Minor: additive cases or optional fields.
- Major: changing an existing case's observable expected result.

Any behavior change must update fixtures and all adapters in the same change set.
