#!/usr/bin/env bash
set -Eeuo pipefail
repo="$(cd "$(dirname "$0")/../.." && pwd)"
temporary="$(mktemp -d)"
trap 'rm -rf -- "$temporary"' EXIT
mkdir -p "$temporary/bin" "$temporary/config" "$temporary/ok" "$temporary/fail"

cat > "$temporary/bin/docker" <<'MOCK'
#!/usr/bin/env bash
set -Eeuo pipefail
if [[ "$*" == *verum-keycloak* && "${FAIL_KEYCLOAK:-0}" == 1 ]]; then exit 1; fi
if [[ "$1" == ps ]]; then printf '0123456789ab\n'; exit 0; fi
if [[ "$1" == exec ]]; then tar -C "$VERUM_CONFIG_DIR" -cf - .; exit 0; fi
printf 'dump de teste\n'
MOCK
chmod +x "$temporary/bin/docker"
export PATH="$temporary/bin:$PATH"
export VERUM_CONFIG_DIR="$temporary/config"

bash "$repo/deploy/scripts/backup.sh" "$temporary/ok"
mapfile -t completed < <(find "$temporary/ok" -mindepth 1 -maxdepth 1 -type d)
[[ "${#completed[@]}" == 1 ]]
(cd "${completed[0]}" && sha256sum -c SHA256SUMS)
[[ "$(stat -c %a "${completed[0]}")" == 700 ]]
[[ "$(stat -c %a "${completed[0]}/verum.dump")" == 600 ]]

if FAIL_KEYCLOAK=1 bash "$repo/deploy/scripts/backup.sh" "$temporary/fail"; then
  echo "O backup parcial deveria falhar" >&2
  exit 1
fi
[[ -z "$(find "$temporary/fail" -mindepth 1 -print -quit)" ]]
echo "Backup: checksums, permissões e descarte de cópia parcial validados."

cat > "$temporary/bin/restic" <<'MOCK'
#!/usr/bin/env bash
set -Eeuo pipefail
if [[ "$1" == cat && "$2" == config ]]; then exit 0; fi
[[ "$1" == backup && " $* " == *" --stdin-from-command -- "* ]]
while [[ "$1" != -- ]]; do shift; done
shift
[[ "${FAIL_RESTIC:-0}" != 1 ]]
"$@" > "$MOCK_RESTIC_ARCHIVE"
MOCK
chmod +x "$temporary/bin/restic"
offsite="$(mktemp -d /tmp/verumoffsiteXXXXXXXX)"
trap 'rm -rf -- "$temporary" "$offsite"' EXIT
mkdir "$offsite/config" "$offsite/state" "$offsite/locks"
export RESTIC_REPOSITORY=s3:https://backup.example.test/verum
export RESTIC_PASSWORD_FILE="$temporary/restic-password"
export MOCK_RESTIC_ARCHIVE="$temporary/offsite.tar"
touch "$RESTIC_PASSWORD_FILE" "$offsite/config/api.env" "$offsite/state/api.current"
bash "$repo/deploy/scripts/backup-offsite.sh" "$offsite"
archive_files="$(tar -tf "$MOCK_RESTIC_ARCHIVE")"
for file in verum.dump keycloak.dump SHA256SUMS data-protection.tar config/api.env state/api.current; do
  grep -Fxq "$file" <<< "$archive_files"
done
if FAIL_RESTIC=1 bash "$repo/deploy/scripts/backup-offsite.sh" "$offsite"; then
  echo 'Falha no Restic deveria falhar o backup externo.' >&2
  exit 1
fi
[[ -z "$(find "$offsite" -maxdepth 1 -name '.offsite-*' -print -quit)" ]]
echo 'Backup externo: conteúdo, propagação de falha e limpeza da cópia de trabalho validados.'
