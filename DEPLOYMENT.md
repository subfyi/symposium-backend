# Versioned GitHub deployment

Repository: `subfyi/symposium-backend` on GitHub.

The deployment account is `iseser@65.109.102.155`. The API uses
`/run/user/1056/backend.sock` and is proxied at `https://iseser.com/api`.
The website and portal share `iseser.com` at `/` and `/portal/`.

This backend uses the same versioned release contract as Autosurf:

1. Push the reviewed branch to GitHub.
2. Publish one `vX.Y.Z` tag on that commit.
3. GitHub Actions tests and publishes the self-contained linux-x64 API with that version.
4. The artifact is streamed to `deploy-app app VERSION backend appsettings.json`.
5. The workflow checks `/api/healthz` after deployment.

`build/version.json` records the version, tag and exact commit in the deployed
artifact. Runtime configuration is excluded from the archive and preserved by
the server-side deployment tool. No database migration is executed by the workflow.
The existing server-side `deploy-app` switches the release symlink and removes
the previous version before restarting. It does not automatically roll back a
failed start. Preserve a release artifact separately when a rollback is needed.

## Release command

From a clean branch, preview the next patch version without changing Git:

```bash
bash scripts/release.sh
```

Publish the first explicit release, or a subsequent version bump:

```bash
bash scripts/release.sh --version 0.1.0 --push
bash scripts/release.sh --minor --push
bash scripts/release.sh --major --push
```

The helper follows Autosurf's `dorel` tag-bump convention but defaults to dry run,
never merges/pulls working files, verifies that the branch is already pushed to
`origin`, and pushes only the newly created annotated tag. A plain branch push
does not deploy. Do not run `--push` until the production cutover is approved.

## Server prerequisites

The `.github/workflows/deploy.yml` workflow uses an Ubuntu 24.04 GitHub-hosted
runner and installs .NET 11. The SDK is constrained by `global.json` to stable
11.0 releases. Self-contained Linux releases include the .NET 11 runtime; the
server does not need a separate shared runtime upgrade. EF Core remains on
10.0.15 for Projectables compatibility. Configure repository secrets:

- `DEPLOY_SSH_KEY`: dedicated private SSH key for the `iseser` account.
- `DEPLOY_SSH_TARGET`: verified deployment `user@hostname`.
- `DEPLOY_SSH_KNOWN_HOSTS`: independently verified SSH host keys.
- `DEPLOY_APPSETTINGS_PATH`: absolute path to the nonempty remote `appsettings.json`
  that `deploy-app` preserves for the `app` deployment.

The target account must provide `deploy-app`; the `backend` service must start
`Symposium.Api.Server` from the selected release. Provision PostgreSQL, private
configuration, SMTP, WebDAV/CDN and public documents separately. Apply reviewed
migrations explicitly after backup/rehearsal, not as a side effect of deployment.
`GENERATE_EF_SCRIPT=true` optionally bundles review-only idempotent migration SQL.

Before release: reconcile Laravel data/IDs and attachments, verify staging HTTP
workflows, approve migration/rollback and confirm `/api/healthz` through the proxy.
See `FUNCTIONAL_WORKFLOWS.md` for functional coverage and migration requirements.

The manual workflow accepts `version` and `deploy` inputs. `deploy=false` builds
and tests without server access. A `v*` tag push builds and deploys automatically.
The live Robinsoft database is `iseser`. The 2026-12-03 cutover imported 401 users,
590 articles, 1,569 authors, 670 attachment records and 26 comments from the verified
`web.sub.fyi` database `iseser_ises`. User IDs and BCrypt password hashes are
preserved. Existing Laravel sessions require a new sign-in. All source tables
are retained in the restricted `legacy_import` schema and in root-only backups
under `/root/iseser-migration-20261203` on both servers.

The website is `https://iseser.com`, the portal is `https://iseser.com/portal/`,
and the API is `https://iseser.com/api`. Legacy portal and API hosts redirect to
these primary paths. Nginx manages public HTTPS certificate renewal through its
existing ACME issuer. Member registration is enabled, and startup migrations
remain disabled.

Mail remains on the original `web.sub.fyi` account using STARTTLS on port 587.
Mail-related DNS records retain their existing values. SMTP authentication was
verified without sending an email message.

Legacy public documents are in `/home/iseser/legacy-public/doc` and legacy uploads
in `/home/iseser/legacy-public/uploads`. The copied 1,175 files were verified by
SHA-256 manifest. All 534 local attachment references exist, and the 136 Google
Drive references retain their original destinations.

New uploads use `/home/iseser/uploads`. The API connects to authenticated WebDAV
on `127.0.0.1:7481`; browsers use signed `/api/storage` URLs. `storage:localRoot`
selects the local signed-file handler. The public upload handler creates new
files and rejects attempts to overwrite existing files using a download token.
The Next.js server uses the internal API on `127.0.0.1:7482`, while browser requests
use the public `/api` path. Both internal listeners bind only to loopback.

## Legacy Archive Visibility

Migration `20261204071521_AddLegacyArchiveVisibility` adds the server-managed
`articles.legacy_archive_published` flag, defaulting to false. It does not alter
approval status. Only approved papers or explicitly flagged legacy archives are
public, and deleted papers remain hidden. Members cannot change the flag or edit
published archives; comments still use the existing owner/admin authorization.

Before deploying this release, back up the database and current backend release,
apply the reviewed additive migration, then run `scripts/publish-legacy-archives.sql`
as the database operator. The script checks the retained Laravel source and exact
2018/2019 counts (98/58 and 150/37 oral/poster), and marks only those 343 original
records. It is transactional and rerunnable; changed counts abort the operation.
No approval notifications are queued and `paper_approved` is preserved.

For rollback, restore the previous backend archive first; the added column and
flags can remain because old code ignores them. The pre-change database dump
is retained for a separately reviewed database restore if needed.
