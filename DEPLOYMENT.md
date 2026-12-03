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
runner and installs .NET 10. Configure repository secrets:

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
The initial Robinsoft installation uses a new PostgreSQL database named `iseser`,
with both existing migrations applied. Subsequent startup migrations are disabled.
SMTP points to the local Postfix relay. WebDAV/CDN and legacy data/files remain
to be configured before a live data cutover. The public domain still points to
Vercel until its DNS is changed. HTTP routing is installed on Robinsoft, and
`/etc/nginx/sites-available/iseser-https.conf.pending` holds the HTTPS configuration
to activate when certificate validation can reach this server.
