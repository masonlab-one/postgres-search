# Releasing

How a change reaches nuget.org. No API key is stored anywhere; publishing uses nuget.org trusted publishing.

## Flow

```mermaid
sequenceDiagram
    autonumber
    actor Dev as Contributor
    actor M as Maintainer
    participant GH as GitHub
    participant CI as ci workflow
    participant RW as release workflow
    participant NG as nuget.org

    Dev->>GH: Pull request to main
    GH->>CI: test against a postgres:17 service, format check, pack
    CI-->>GH: required check "dotnet"
    M->>GH: Squash-merge
    M->>GH: Create release with tag vX.Y.Z on main
    GH->>RW: push tag v*
    RW->>RW: Fail unless the tag is on main and CHANGELOG.md has the version
    RW->>RW: dotnet test (postgres:17 service), then dotnet pack -p:Version=X.Y.Z
    RW-->>M: Waits for "nuget" environment approval
    M->>RW: Approve
    RW->>NG: NuGet/login trades the GitHub OIDC token for a 1-hour key
    RW->>NG: dotnet nuget push (skip duplicates)
```

## Before tagging

1. Move entries from `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt` (previews before 1.0.0 may keep them
   unshipped).
2. Rename `[Unreleased]` in `CHANGELOG.md` to the version and date, and add a fresh `[Unreleased]`.
3. Merge that change to `main`.

## Guards

- `main` is protected: no force-push, no deletion, pull request and the `dotnet` check required.
- The release workflow refuses tags that are not on `main` or have no section in `CHANGELOG.md`.
- The `nuget` environment needs a maintainer's approval before anything is published.
- A version on nuget.org cannot be deleted, only unlisted. Use a new version to fix a bad release.
- After a release is published, the `issues` workflow comments the version on every issue fixed in it and closes them.
