# Mapset Verifier

Open **Edit → Mapset Verifier**, or add the dock tab through **Layout**.
The panel offers **General** and the current difficulty. Switching the editor's
difficulty tabs switches the canvas and the difficulty report together. Each
timestamp in an issue seeks independently; issues associated with another loaded
difficulty select that difficulty before seeking. Groups collapse and provide
**Copy all**. Check titles and messages retain upstream English wording.

The top row contains General/current-difficulty status tabs, a refresh icon and
the upstream version. Status icons summarize the complete category, independently
of display filters. Colored severity pills select one severity at a time; clicking
the active pill restores all severities. The default view is unfiltered.
Error/information pills appear when present. Filters use the cached report and
preserve the current check snapshot. Chevrons expand or collapse check groups.
The right scrollbar supports thumb dragging and track clicks. Clickable timestamps
show a hand cursor and an underline on hover. **Copy all** and **Fix for me** share
a persistent button background and border, hand cursor and hover highlight.
**Copy all** then shows the same localized clipboard confirmation as
osu! Web for two seconds, fading during the final 400 ms.

**Refresh** checks an exported snapshot of all loaded difficulties, including
unsaved edits, with the current tiny-droplet compensation setting. It does not
write original beatmaps or create undo entries. Content commits, undo/redo and difficulty-set changes schedule an automatic check
after one second without another edit. Checks wait for editing gestures and
transactions to finish and for the panel to be visible. New edits retire an
in-flight check so older results cannot publish. Viewport, selection and playback
position changes do not schedule checks. **Refresh** also runs a check immediately. Difficulty interpretations affect checking only. General checks see the
loaded project and its copied mapset media, rather than every difficulty present
on disk. Media/storyboards and `skin.ini` are copied to temporary storage, with a
512 MiB non-video / 4 GiB video / 50,000-file limit; conflicting resource names fail explicitly.
Copies check cancellation and the byte limits as data is written. Checking
runs in a cancellable standalone process with a three-minute timeout.

Video resolution and audio-track checks use the packaged FFmpeg metadata probe
for references in both `.osu` and shared `.osb` files, including FLV, MPG and M4V.
They retain the pinned upstream check identities, messages, severities and
resolution threshold (either axis exceeding 1280×720). The probe does not start
playback, and checking remains available with video/storyboard display disabled.
Missing and unreadable videos retain their respective upstream diagnostics.
Other built-in checks continue to inspect the exported mapset snapshot, including
storyboard sprite/animation resolution, Overlay layers, storyboard samples,
video usage/offset consistency and resource usage.

## Timing fixes

**Fix for me** sits beside **Copy all**. It acts on the current difficulty across
the full song. Each application is one undo step and refreshes the report.
Checking and exporting alone preserve authored offsets.

Start with **Unsnapped hit objects** (Minor). A one-millisecond offset can also
appear as a rare rhythm. The fix checks reported integer timestamps against the
verifier's 1/16, 1/12, 1/9, 1/7 and 1/5 grids. A Stream or Stack can have a
correctly exported first fruit but a truncated start that shifts later fruits.
The fix restores the fractional start when all changed timestamps are reported
one-millisecond corrections. It keeps the parent editable. Occupied destinations
and invalid spinner durations are skipped.

**Unsnapped timing lines** covers suspected one-millisecond red/green-line offsets.

If another object/timing/Kiai category also has eligible one-millisecond offsets,
**Fix for me** asks whether to fix the current section or all three categories.
A single affected category fixes directly. Both choices are one undoable edit;
Cancel or Escape preserves the document. Detection uses the current authoring data.

The **Unsnapped kiai** Minor group offers **Fix for me** for one-millisecond
start/end offsets. It changes Kiai transitions independently of SV, samples and
volume, preserving coincident or occupied timing boundaries. Validation must
preserve authored and exported NM/HR events and samples before one undoable edit
commits.

**Concurrent or conflicting timing lines** preserves the first red line's BPM
and the last green line's SV when consolidating same-type duplicates. For a
red/green pair it matches volume, sample bank, index and Kiai to the effective
settings at that time. The editor compares gameplay and samples before committing.
**Unused timing lines** remains a read-only report with **Copy all**.

**Hit objects potentially snapped to the wrong red line** and both severities of
**Wrongly or inconsistently snapped hit objects** are read-only. Use the timestamp
links to review the rhythm against the music or **Copy all** to share the findings.

## Local preparation and AI development

The engine is a separate GPL-3.0 program. The editor exchanges
request/result JSON files and does not reference upstream assemblies. The pin in
`eng/mapset-verifier.json` specifies release, immutable commit and archive SHA-256.
Prepare that exact version with Python 3 and the pinned .NET SDK:

```sh
python scripts/Build-MapsetVerifier.py
```

Local builds locate the engine under `artifacts/mapset-verifier/<runtime>/`.
Windows, Linux and Mac publication scripts bundle the pinned engine and licenses under
`mapset-verifier/`. They publish the engine without its own .NET runtime. A separate
`FruitsAtelier.MapsetVerifier.Launcher` process next to the editor uses the editor's
bundled runtime and version; an assembly load context resolves MV's managed and
native dependencies from its own directory. The editor does not load MV assemblies.
Local engine preparation without `--shared-runtime` still produces a standalone
self-contained executable for development checks.

`Upstream.Build.targets` removes `Serilog.AspNetCore` from the upstream logging
project's package references. The command-line host retains Serilog and its sinks
without importing the ASP.NET Core shared framework. Upstream source files remain
unchanged; the adapted dependency locks record the resulting graph.

`FruitsAtelier-MapsetVerifier-TAG-source.zip` is generated beside the engine outputs
and copied beside release packages as a separate attachment. It contains the full
pinned upstream archive, adapter and launcher sources/licenses, build override,
dependency locks, SDK configuration and build script. Keep it available alongside
the binary Release; `mapset-verifier/SOURCE.txt` identifies the attachment and its
download location. The adapter build instructions are in `tools/MapsetVerifier.Host/`.

The Mac app keeps the engine in `Contents/MacOS/mapset-verifier/` and its
dependency licenses in
`Contents/Resources/mapset-verifier/`, so resource directories are not treated as
nested code bundles during signing. Packaging verifies the complete app signature.
The corresponding-source ZIP is placed beside the app under `artifacts/macos/`.

AI development follows the upstream-check rule in [AGENTS.md](../AGENTS.md).
`python scripts/Update-MapsetVerifier.py` explicitly checks GitHub's latest formal
release; drafts and prereleases are excluded. Run with `--update-locks` on the
build script when accepting a changed pin, for `win-x64`, `osx-arm64`, `osx-x64` and `linux-x64`.
`Run-Editor.cmd` and ordinary builds neither select a newer version nor perform
upstream update checks. An offline session can continue using the existing pin.
The upstream check requires network access to `api.github.com`, and a changed pin
also downloads its source from `codeload.github.com`. Engine preparation can also
download source archives and restore NuGet dependencies. For AI runs in restricted
environments, follow the first-invocation network-permission rule in
[AGENTS.md](../AGENTS.md#validation-and-documentation).

### GitHub authentication and troubleshooting

The updater uses `GH_TOKEN`, then `GITHUB_TOKEN`, when set. Otherwise it uses an
authenticated GitHub CLI (`gh auth login --hostname github.com`) if available,
without extracting or saving its token. With neither credential source it makes
anonymous requests, which share GitHub's 60-request hourly quota for the public
outbound IP. Git credentials used for pushing and network execution permissions
do not automatically authenticate Python's HTTP requests.

Before declaring an upstream check unavailable:

1. Run the repository updater with the required network execution permissions.
   Reuse its authentication handling instead of replacing it with an anonymous
   HTTP request.
2. If authentication needs diagnosis, check only whether `GH_TOKEN` or
   `GITHUB_TOKEN` is set, and use `gh auth status --hostname github.com` without
   `--show-token`. An explicit environment token takes precedence over stored CLI
   credentials; an expired token needs correction, not an anonymous retry.
3. Diagnose the actual response. HTTP 403 with `X-RateLimit-Remaining: 0`
   indicates an exhausted quota; inspect `X-RateLimit-Limit` and
   `X-RateLimit-Reset`. The updater reports anonymous quota limits and UTC reset
   times. Do not assume every 403 is rate limiting or infer which client consumed
   a shared IP's quota. Connection timeouts are separate network failures.
4. When needed, compare authenticated access using
   `gh api --hostname github.com --include repos/Naxesss/MapsetVerifier/releases/latest`.
   A successful release query is diagnostic only: rerun the full updater to verify
   the release tag's immutable commit. Retain the existing pin and report the
   specific remaining failure if the complete check cannot succeed. Authenticated
   CLI failures must not fall back to anonymous requests.

Treat tokens as secrets. Only send them as authentication to GitHub's intended
API host, `api.github.com`, over HTTPS. Never include token values in URLs,
command-line arguments, logs, exception details, documentation, commits, chat,
screenshots, or third-party requests. Do not dump environment variables, run
`gh auth token`, enable credential-bearing HTTP debug traces, or export stored
CLI credentials to diagnose this check. Use `gh api` to keep stored credentials
inside the CLI. The updater's source-archive download from `codeload.github.com`
does not receive an Authorization header. Tests use synthetic token values only.

See GitHub's [REST API rate limits](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api)
and the CLI's [authentication environment variables](https://cli.github.com/manual/gh_help_environment).

## GitHub update PRs

The **Mapset Verifier upstream** workflow checks daily at 03:23 UTC and supports
manual dispatch. A newer stable release updates the pin and runtime dependency
locks on `codex/update-mapset-verifier`, then creates or updates a PR targeting
`dev`. It explicitly dispatches **Desktop regression** on that branch because PRs
created with `GITHUB_TOKEN` do not trigger ordinary PR workflows. The regression
includes the actual engine, shared editor interaction checks and desktop packaging.
The workflow does not merge, tag or publish FruitsAtelier releases. Review and
merge the PR, then use the normal [release process](RELEASING.md).

Scheduled workflows become active when this workflow reaches the repository's
default branch. GitHub Actions must permit `GITHUB_TOKEN` to create pull requests.
Build/API failures fail the workflow instead of silently advancing the pin.

## Verification and dependency limits

`App.Tests --mapset-verifier-check` covers timestamp tokenization, active difficulty
identity, task retirement, resource snapshots and interaction without content edits.
`App.Tests --mapset-verifier-engine-check` runs actual upstream checks against an
exported fixture with two unsubmitted difficulties. Windows `--render-check
--mapset-verifier-render-check` checks timestamp input and captures English/Chinese
panels at compact/wide sizes and 96/144/192 DPI in
`artifacts/tests/mapset-verifier/native/`.

The pinned upstream dependency graph currently reports NuGet advisories for
AutoMapper, MessagePack, SignalR and ImageSharp. Those warnings remain visible in
engine builds; the integration does not suppress audit results or silently replace
upstream dependency APIs. The separate process, resource allowlist, cancellation
and timeout limit operational exposure but do not constitute a security sandbox.
Review these dependencies before distributing the engine with untrusted mapsets.
