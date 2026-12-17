## Git Workflow

Whenever you are asked to implement a feature, task or fix a bug that is tracked in a GitHub issue, follow these steps:

1. Assign the GitHub issue to yourself and move it to "In Progress" state.
2. Before editing files, fetch the latest main from origin, create a descriptive branch from origin/main, and switch the local working copy to it. Verify the new branch is checked out before proceeding (for example: git fetch origin main followed by git switch -c feature/short-description origin/main).
3. After applying and verifying the code changes, stage and commit all changes with a clear conventional commit message.
4. Push the new branch to `origin`.
5. Use the GitHub tool/MCP to open a pull request against `main` with a summary of the changes and assign it to yourself.
6. Tick the Acceptance criteria items in the GitHub issue's Description.
7. Move the GitHub issue to "In review" state.
8. Any follow up changes requested during the review should be made in the same branch/PR and pushed to `origin` in a new commit.

Whenever you are asked make a change that is not tracked in a GitHub issue (e.g. small refactor, adding documentation, etc.), follow these steps:

1. Before editing files, fetch the latest main from origin, create a descriptive branch from origin/main, and switch the local working copy to it. Verify the new branch is checked out before proceeding (for example: git fetch origin main followed by git switch -c feature/short-description origin/main).
2. After applying and verifying the code changes, stage and commit all changes with a clear conventional commit message.
3. Push the new branch to `origin`.
4. Use the GitHub tool/MCP to open a pull request against `main` with a summary of the changes and assign it to yourself.
5. Any follow up changes requested during the review should be made in the same branch/PR and pushed to `origin` in a new commit.
