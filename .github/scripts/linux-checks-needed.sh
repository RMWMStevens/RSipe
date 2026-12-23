#!/usr/bin/env bash
#
# Says whether ci.yml runs shellcheck, actionlint and the tests of deploy/. They mostly check
# deploy/ and .github/, so a push skips them when both are the same as in the last green run of
# ci.yml on main.
# Not the push before: a run that failed or never started tested nothing. A push that changes only
# the app skips test-service.sh too, although that test runs the app. A full run (FULL_RUN=true), a
# run by hand and a pull request always run them (ci.yml skips actionlint in a light run), and so does
# a push when that run cannot be found or compared.
#
# Prints the reason and writes needed=true or needed=false to GITHUB_OUTPUT. Run it in a checkout with
# the full history, with GITHUB_EVENT_NAME, GITHUB_REPOSITORY and GITHUB_OUTPUT as Actions sets
# them, FULL_RUN as ci.yml does, and GH_TOKEN with the permission "actions: read".

set -euo pipefail

answer() {
  echo "$2"
  echo "needed=$1" >> "${GITHUB_OUTPUT:?set GITHUB_OUTPUT, as Actions does}"
  exit 0
}

[[ "${FULL_RUN:-false}" != true ]] || answer true "Linux checks run: this is a full run."

[[ "${GITHUB_EVENT_NAME:?set GITHUB_EVENT_NAME, as Actions does}" == push ]] ||
  answer true "Linux checks run: this run was not started by a push."

runs="repos/${GITHUB_REPOSITORY:?set GITHUB_REPOSITORY, as Actions does}/actions/workflows/ci.yml/runs"
sha="$(gh api "${runs}?branch=main&status=success&per_page=1" --jq '.workflow_runs[0].head_sha // empty')" ||
  answer true "Linux checks run: gh could not read the list of runs (see its error above)."

[[ -n "$sha" ]] || answer true "Linux checks run: there is no green run of ci.yml on main."

changed="$(git diff --name-only "$sha" HEAD -- deploy .github)" ||
  answer true "Linux checks run: git cannot compare with ${sha}, the last green run on main (see its error above)."

[[ -n "$changed" ]] ||
  answer false "Linux checks skipped: deploy/ and .github/ are the same as in ${sha}, the last green run on main."

answer true "Linux checks run: changed since ${sha}, the last green run on main:
${changed}"
