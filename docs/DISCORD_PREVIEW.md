# Experimental Discord test packages

The `Discord preview package` workflow tests an exact commit from a
shared `codex-discord-bug-fix` branch. An external controller supplies the Discord task
ID, branch name and full commit SHA through `workflow_dispatch`. The workflow
must be installed on `main`; it rejects a SHA that no longer matches the named
branch before checking out source.

Preview runs share a fixed concurrency group. The controller accepts one repair
at a time and waits for its package result before releasing its workflow slot.
Subsequent repairs retain the branch's current commits; it is not reset between
requests.

The GitHub-hosted Windows runner has read-only repository permissions.
The workflow receives no OpenAI, Discord or source-write secrets. It prepares
the pinned Mapset Verifier and recording encoder, builds the solution and
checks the extracted self-contained Windows package.

GitHub retains the [test package and separate source artifacts](RELEASING.md#discord-test-packages)
for seven days. Sign in to download them from the run page. Extract each
`0.0.2-alpha.<run-number>` build into a separate test installation.
The workflow does not publish a Release, update the stable feed or merge source.
