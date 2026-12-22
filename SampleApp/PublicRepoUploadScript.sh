#!/bin/sh
# Clone the public sample app repo, copy SampleApps into it, and push to main_ci.
# Restored from feature/SD-4537_Next_Release_Branch. The release tag is published
# separately by post_build.sh.
# Jenkins provides GIT_ACCESS_TOKEN_FOR_PUBLIC_SAMPLE_APP. The agent has no GitHub SSH key.
set -e
set +x

if [ -z "${GIT_ACCESS_TOKEN_FOR_PUBLIC_SAMPLE_APP:-}" ]; then
    echo "Error: GIT_ACCESS_TOKEN_FOR_PUBLIC_SAMPLE_APP is not set."
    exit 1
fi

GIT=$(command -v git)
PUBLIC_REPO_NAME="unity-openwrap-sdk-samples"
# TODO: Changing the sample app branch from main to main_ci for testing purposes.
SAMPLE_APP_BRANCH="main_ci"
REPO_URL="https://github.com/PubMatic/${PUBLIC_REPO_NAME}.git"
# GitHub git remotes need a username in the URL. A bearer header still makes git
# ask for a username, and the agent has terminal prompts disabled.
AUTH_REPO_URL="https://x-access-token:${GIT_ACCESS_TOKEN_FOR_PUBLIC_SAMPLE_APP}@github.com/PubMatic/${PUBLIC_REPO_NAME}.git"
export GIT_TERMINAL_PROMPT=0

echo "Cloning ${PUBLIC_REPO_NAME} branch ${SAMPLE_APP_BRANCH}."
$GIT clone --branch "$SAMPLE_APP_BRANCH" "$AUTH_REPO_URL"
$GIT -C "$PUBLIC_REPO_NAME" remote set-url origin "$REPO_URL"

INTERNAL_REPO_SAMPLE_APP="SampleApps/"
PUBLIC_REPO_DEST="${PUBLIC_REPO_NAME}/"

cp -R "$INTERNAL_REPO_SAMPLE_APP" "$PUBLIC_REPO_DEST"

cd "$PUBLIC_REPO_NAME"
$GIT config user.email "jenkins@pubmatic.com"
$GIT config user.name "jenkins"
$GIT add .
if $GIT diff --cached --quiet; then
    echo "No sample app changes to push."
else
    $GIT commit -m "Release ${SDK_UNITY_PACKAGE_VERSION:-}"
    $GIT push "$AUTH_REPO_URL" "HEAD:${SAMPLE_APP_BRANCH}"
    echo "Pushed the sample app to ${SAMPLE_APP_BRANCH}."
fi

cd ..
rm -rf "$PUBLIC_REPO_NAME"
