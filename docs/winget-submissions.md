# Winget submissions

**English** · [Español](winget-submissions.es.md)

Maintainer instructions for CyberManager submissions. Automatic releases keep queued PRs frozen by default.

## Preparation and activation

The kit stays idle until the maintainer configures the repository's `WINGET_PAT` secret. Preparation does not submit packages or change Microsoft's PRs.

Before activation, confirm that the published release contains the three manifests and the installer with its correct hash. The script requires the published installer's type, scope and elevation to match the prepared template. The installer installs for all users and requires elevation.

An older manifest declaring user scope is rejected before any GitHub writes. Publish corrected manifests with a new release; editing the template does not change assets from earlier releases. Do not replace the old installer or reuse its version.

## Replacing a defective queued version

Automatic release submissions still freeze a PR with `Validation-Completed`. If its installer has a confirmed defect, publish a corrected stable release with a higher version and its own installer assets first. Never replace a binary at the old URL or reuse the old version number. The explicit exception below restarts validation and review; it does not guarantee the same review priority.

Run the submission workflow manually, supplying all three replacement fields:

```powershell
gh workflow run submit-winget.yml --repo CyberGems/CyberManager -f release_tag="v{version}" -f replace_queued_pr="{number}" -f replace_queued_version="{defective-version}" -f replacement_reason="{reason}"
```

- `inputs.release_tag` identifies the latest published stable release, which must be newer than the queued version.
- `inputs.replace_queued_pr` identifies the exact existing PR. The script refuses missing, mismatched or multiple pending package PRs instead of creating another one or closing duplicates.
- `inputs.replace_queued_version` must match the defective version currently in that PR.
- `inputs.replacement_reason` is a nonempty, single-line explanation of at most 1000 characters. It is recorded in the managed PR description while preserving reviewer notes.

The script pauses review by converting the PR to a draft, advances its existing branch with a non-forced commit, verifies the version, file set and manifest blob hashes, then restores review readiness. A PR that was already a draft stays a draft.

If replacement or verification fails after pausing, inspect the PR and leave it in draft until the corrected manifests are confirmed; retrying an already recorded replacement makes no further writes or automatic draft changes.

For local use, pass `--replace-queued-pr`, `--replace-queued-version` and `--replacement-reason` alongside `--manifest-directory`. Hosted release, push and pull-request events cannot request the exception.

The token needs access to the owned fork and upstream PRs, including `workflow` when the branch incorporates upstream workflow changes. The default flow also checks the freeze again before updating a branch, so validation completing during a run cannot silently unfreeze it.
