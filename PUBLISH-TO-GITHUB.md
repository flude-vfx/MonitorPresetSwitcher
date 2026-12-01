# Publish to GitHub

The source directory is ready to become a public repository. The `.gitignore`
file prevents your local `monitor-presets.json` from being committed.

## 1. Create the repository

1. On GitHub, choose **New repository**.
2. Name it `MonitorPresetSwitcher`.
3. Choose **Public**.
4. Do **not** initialize it with a README, `.gitignore`, or license: this project already contains them.

## 2. Commit, connect, and push

Run these commands from the project folder after replacing the placeholder values:

```powershell
git init
git add .
git config user.name "Falk Lude"
git config user.email "YOUR-GITHUB-EMAIL"
git commit -m "Initial public release v1.0.0"
git remote add origin https://github.com/YOUR-ACCOUNT/MonitorPresetSwitcher.git
git branch -M main
git push -u origin main
```

GitHub may open a browser to authenticate. Use your own GitHub account to complete that step.

## 3. Publish v1.0.0

1. In the GitHub repository, open **Releases** and choose **Draft a new release**.
2. Create the tag `v1.0.0`.
3. Use `RELEASE-NOTES-v1.0.0.md` as the description.
4. Upload `MonitorPresetSwitcher-v1.0.0-portable.zip` as the release asset.
5. Publish the release.

The source ZIP is optional: GitHub automatically provides source archives for every release tag.

## Before publishing

Confirm that `monitor-presets.json` is not listed by `git status`. It contains
your local setup and is not intended for public sharing.
