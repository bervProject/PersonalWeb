#!/usr/bin/env bash
# Repository smoke checks. Run from anywhere; works locally and in GitHub Actions.
set -u
cd "$(git rev-parse --show-toplevel)"

fail=0
report() { echo "FAIL: $1"; fail=1; }

# 1. Removed projects/files must not exist (build-output leftovers are ignored).
removed_dirs=(
  PersonalWeb.Api PersonalWeb.Api.Test PersonalWeb.Api.Integration.Test
  PersonalWeb.AppHost PersonalWeb.MigrationService PersonalWeb.ServiceDefaults
  PersonalWeb.Admin .bob
)
removed_files=(docker-compose.yml admin-vite-migration-plan.md docs/portfolio-cms-plan.md)

for d in "${removed_dirs[@]}"; do
  [ -e "$d" ] || continue
  if [ -n "$(git ls-files -- "$d" | head -n 1)" ]; then
    report "removed project '$d' still has tracked files"
  elif [ -n "$(git ls-files --others --exclude-standard -- "$d" | grep -Ev '(^|/)(bin|obj|node_modules|dist|coverage)/' | head -n 1)" ] \
    && [ "$d" != ".bob" ]; then
    # Untracked, non-ignored source files. Build output is ignored here.
    report "removed project '$d' still has untracked source files"
  fi
done
for f in "${removed_files[@]}"; do
  [ -e "$f" ] && report "removed file '$f' still exists"
done

# 2. Back4App references only allowed in the migrator, specs, docs, and this script.
pattern='parseapi\.back4app\.com|X-Parse-'
matches=$(git grep -I -l -i -E "$pattern" --cached --others --exclude-standard -- . \
  ':(exclude)tools/PersonalWeb.Migrator' \
  ':(exclude)tools/PersonalWeb.Migrator.Tests' \
  ':(exclude).kiro' \
  ':(exclude)docs' \
  ':(exclude)scripts/smoke-checks.sh' 2>/dev/null)
if [ -n "$matches" ]; then
  report "Back4App references outside tools/PersonalWeb.Migrator:"
  echo "$matches" | sed 's/^/  /'
fi

# 3. No service-role key mentions in web/.
sr=$(git grep -I -l -i -E 'service_role|service-role' --cached --others --exclude-standard -- web 2>/dev/null)
if [ -n "$sr" ]; then
  report "service_role found in web/:"
  echo "$sr" | sed 's/^/  /'
fi

if [ "$fail" -eq 0 ]; then echo "Smoke checks passed."; fi
exit "$fail"
