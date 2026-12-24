# PILOT.md

What a plane can and cannot do in this repo. The node quotes this page whole into the planner, worker and reviewer
briefs, so it stays short. `CLAUDE.md` holds the layout, the rules that bite and what was measured on a bench; this page
holds only what a flight needs to plan, build, check and land.

## Flight code

This repo's flights are coded `USB` and the issue number: the flight on issue 12 is `USB12`, on branch `flight/usb12`. A
further flight on the same issue takes a letter, a to e (`USB12a`).

## What a plane can and cannot do

- A plane is a git worktree at `<repo>/.claude/worktrees/<code>` on `flight/<code>`. Work and commit only there. Do not
  push, open a PR or merge; the controller lands the flight. Leave nothing uncommitted, and put scratch output
  outside the plane.
- **A plane has nobody to plug anything in, so it proves nothing about real hardware.** It may read the tree
  (`usbtree --once` opens no device). It never waits on a watch, and never disables, restarts or removes a device to make a
  change happen: it may be the owner's camera. What a change does when a device comes or goes is not known until the
  owner has tried it: the report says so in those words, and names the command and what to plug.
- **A plane never runs `bench/linux.sh`**: it loads and unloads a kernel module. CI runs it on every PR, with a device made
  of software in a real Linux kernel, and that is the proof of a change under `Linux/`. On a Windows node only the
  parsing there can be checked.
- What a plane can prove: the comparison of two trees, the watch over a fake backend, and the parsing of ids, sysfs names
  and device events. A constant or a binding comes from Microsoft's or the kernel's headers or documentation, never from
  memory, and the report names the source.
- This repo has no sibling dependencies, so a plane builds everything it needs. What consumes it (`tianwen` first) cannot
  be built from a plane: a change's effect there is named in the leg's report, not checked, and a change a consumer must
  make is its own flight in that repo.
- Never wait with a job that sleeps or polls: use `pilot leg wait --for-file <path>` and end the turn. Long builds
  and test runs go through `pilot run -- <command>`. The machine is shared, so a job may wait its turn first.

## Build and check

Always `-c Release`, as CI does. Run from the repo root.

```bash
dotnet build USB.Lib.slnx -c Release
dotnet test --project src/USB.Lib.Tests -c Release --no-build --filter-class "SharpAstro.Usb.Tests.<Class>"
```

- Tests are xunit.v3 with Shouldly on Microsoft.Testing.Platform, so the project goes behind `--project`, and tests are
  picked with `--filter-class` or `--filter-method`: the node refuses `--filter` here. The whole suite is CI's; a leg runs
  the tests of its change.
- The tests are all in memory: no real device, process or wait. `FakeBackend` stands in for a platform, `ILinuxFileSystem` for
  sysfs, and time is the injected `TimeProvider`.
- A fix for something seen on a bench has a test with the ids or names as they were read there.
- AOT and trimming must stay clean: no reflection, and native calls through `LibraryImport`, never `DllImport`.

## Compatibility and release

- **Merging to `main` publishes** `SharpAstro.Usb` to nuget.org. There is no separate release step and no preview package,
  so what lands on main ships, and a consumer waits for it.
- A flight that adds API bumps `VersionMajorMinor` in the root `Directory.Build.props` (additive is a minor, a break is a
  major). There is no changelog: the PR's description is the release note, so it says what changed and what a caller must do.
- Callers rely on "The contract" in the README. A change to one of its lines is a break, even when everything still compiles.
- What is measured on a bench goes into `CLAUDE.md` under "Measured", with the hardware, the system and the date.

## How a flight merges

- main has no merge queue. A PR lands by squash or rebase, never as a merge commit. Take main by a merge
  (`git fetch origin`, `git merge origin/main`), never a rebase, and never push with `--force`. A merge that resolved a
  conflict cannot be rebased onto main; say so in the leg's report, so the PR lands squashed.
- Keep a flight's commits few and each one whole.

## Writing

No em-dashes, and no `--` in their place: a full stop, a comma, a semicolon or parentheses. This holds for prose,
comments and commit messages. Keep existing comments unless they are outdated or wrong.
