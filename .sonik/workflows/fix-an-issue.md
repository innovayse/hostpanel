# Workflow: fix a GitHub issue

1. **Read the issue** with `gh issue view <number>`. Check that nobody else has claimed it. Then leave a comment
   saying you are taking it.
2. **Make a branch from `develop`:** `git switch -c fix/<number>-<short-name> --no-track origin/develop`.
3. **Find the code.** Search by meaning first. Then read the section of `rules/project.md` for that area.
4. **Make the change** following the rules in [`SONIK.md`](../../SONIK.md). Add doc comments. If you add an error
   code, add its sentence in en, ru and hy. If the change shows in the UI, add its texts in every locale.
5. **Check only what you changed.** Use the lint and the tests of the app you touched (see `SONIK.md`).
6. **Update the docs** in `docs/en`, `docs/ru` and `docs/hy` when the change affects what users or operators do.
7. **Open the pull request against `develop`** with `gh pr create --base develop`. Write `Fixes #<number>` in the
   description and say how you checked the change. If Sonik AI helped, say so in the pull request.
