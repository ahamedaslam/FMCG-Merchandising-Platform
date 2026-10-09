# Git workflow

A simple, safe way to work on FieldOps with Git, alone or in a small team. All commands are PowerShell
from the repository root.

## What is (and isn't) in the repository

**Committed:** source code, tests, docs, EF migrations, `packages.lock.json` files, `web/package-lock.json`,
`.env.example`, Docker files.

**Never committed** (`.gitignore` already handles these):
- `bin/`, `obj/`, `node_modules/`
- the built app in `src/FieldOps.Api/wwwroot/`
- Playwright `test-results/`
- `.env`
- `.vs/` and other IDE settings

**Secrets never live in the repository.** In development they are stored with `dotnet user-secrets`,
outside the folder. For Docker they go in `.env`, which is git-ignored. If a secret is ever committed,
deleting the file is not enough: **change the password**, because Git history keeps the old version.

Before every commit, look at what you're about to commit:

```powershell
git status
git diff --staged
```

## Branches

- `main` always builds and its tests pass. Don't commit to it directly once others work on the project.
- One short-lived branch per change, named after what it does:
  `feature/visit-filters-panel`, `fix/overdue-count-timezone`, `docs/deployment`.

```powershell
git switch main
git pull                       # if there is a remote
git switch -c feature/visit-filters-panel
```

## Commits

Small commits, each one a single logical change that builds and passes its tests. Write messages in the
imperative, with a short first line and an optional body explaining *why*:

```
Add collapsible filters panel to the visit list on phones

The filters took half the screen on a Pixel 7. They now fold into a
"Filters" button below the sm breakpoint; desktop is unchanged.
```

## Before you push or open a pull request

Run the same checks the project relies on. Each one must pass:

```powershell
dotnet build                                   # warnings are errors
dotnet test tests\FieldOps.UnitTests
dotnet test tests\FieldOps.IntegrationTests    # Docker running, or FIELDOPS_TEST_ADMIN_CONNECTION set
cd web
npm run typecheck; npm run lint; npm test
npm run e2e                                    # needs the API running; see README
cd ..
```

**Database changes:**
- Add a migration (`dotnet ef migrations add <Name> ...`) in the same commit as the model change.
- Never edit a migration that has already been applied anywhere else; add a new one instead.
- Regenerate `database/initial-create.sql` if you keep it in step (see README).

## Pull requests (when there is a remote, e.g. GitHub)

```powershell
git push -u origin feature/visit-filters-panel
gh pr create --fill            # or open the PR on github.com
```

A good pull request:
- **Says what changed and why**, links the requirement or business rule (BR-n) it touches, and
  lists how it was tested (commands and results).
- **Is small enough to review** in one sitting.
- **Includes screenshots** (desktop and phone) for UI changes.

Merge with **squash** so `main` has one commit per change, then delete the branch.

## Releases

Tag what you deploy, so you can always find and rebuild it:

```powershell
git tag -a v1.0.0 -m "MVP: ABC Supermarket scenario end to end"
git push origin v1.0.0
```

## First-time setup of a remote

The repository was created locally (branch `main`). To publish it, create an **empty private**
repository on GitHub (no README or .gitignore), then:

```powershell
git remote add origin https://github.com/<you>/fieldops.git
git push -u origin main
```
