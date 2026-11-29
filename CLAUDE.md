# CLAUDE.md

## Testing

When testing something that needs player input (movement, looking around, key presses, gamepad), do not simulate the input yourself.
Instead, give the user a short numbered list of steps to try in Play mode and what they should expect to see, then wait for their feedback.

## Development practices

What the user authorizes or recommends.
Keep this section updated: when the user states a new authorization or preference about how to work, add it here (and remove what no longer applies).

### Git

- Commit continuously while working, without being asked: commit each feature or step as soon as it is done, so work on several features ends up as several commits.
- Push only when the user asks.
- Don't keep old or unused files in the repo, models included. Raw asset downloads stay local in `SourceAssets/` (gitignored); only what the game uses goes in `Assets/`.
- Make separate commits for separate features, and for a change the user asks to have in another commit.
- Amending commits and force-pushing is OK, even for commits that are already pushed. Use `--force-with-lease`, and check `origin/main` before saying what was or wasn't pushed.
- Baked lighting data (`Assets/Scenes/**/*.bytes`) is not committed, not even with LFS: it is gitignored and baked again (Tools > Lighting > Bake section GI).
- `TASK.md` is the local plan and is gitignored: never commit it. Add new tasks and known issues to it.

### Unity Editor

- Stopping a running Play session is OK, without asking.
- Build the Android APK to `Builds/TetoPet.apk`, but don't install it: the user installs it on the phone with `adb install`.
- Photos must not persist between Play sessions in the Editor.

### Choosing a solution

- Prefer the simplest setup: no script when a component or an asset setting is enough.
- Say so when there is a better idea than the one proposed, and give an opinion when asked for one.
- Ideas that appear during development are usually good: suggest them and keep them, and update the design document to match.
- Once a plan is agreed, continue until it is done or blocked.

### Comparing and debugging

- Temporary toggles and debug tools are welcome to compare solutions or test a theory.
- Remove them when the user says so. Debug views worth keeping become components without keys, for a later debug menu.
