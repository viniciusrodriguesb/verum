#!/usr/bin/env bash
set -Eeuo pipefail
umask 077

root="${1:-/opt/verum}"
[[ "$root" =~ ^/[a-zA-Z0-9/_-]+$ && "$root" != "/" && -d "$root/config" && -d "$root/state" && -d "$root/locks" ]] || {
  echo 'Informe a raiz preparada da implantação.' >&2
  exit 1
}
: "${RESTIC_REPOSITORY:?Configure o repositório S3 externo do Restic}"
: "${RESTIC_PASSWORD_FILE:?Configure o arquivo de senha do Restic}"
[[ "$RESTIC_REPOSITORY" == s3:https://* && -r "$RESTIC_PASSWORD_FILE" ]] || {
  echo 'Use um repositório S3 por HTTPS e um arquivo de senha legível.' >&2
  exit 1
}

scripts="$(cd "$(dirname "$0")" && pwd)"
export VERUM_CONFIG_DIR="$root/config"
exec 8>"$root/locks/backup.lock"
flock -x 8
restic cat config >/dev/null

staging="$(mktemp -d "$root/.offsite-XXXXXX")"
dump=''
cleanup() {
  if [[ -n "$dump" ]]; then
    rm -f -- "$dump/verum.dump" "$dump/keycloak.dump" "$dump/SHA256SUMS" "$dump/data-protection.tar"
    rmdir -- "$dump"
  fi
  rmdir -- "$staging"
}
trap cleanup EXIT

bash "$scripts/backup.sh" "$staging"
dumps=("$staging"/verum-*)
[[ "${#dumps[@]}" == 1 && -d "${dumps[0]}" ]]
dump="${dumps[0]}"
api="$(docker ps -q --filter label=com.docker.compose.project=verum-api --filter label=com.docker.compose.service=api)"
[[ "$api" =~ ^[a-f0-9]{12,64}$ ]] || { echo 'Esperado um container Verum API em execução.' >&2; exit 1; }
docker exec "$api" tar -C /var/lib/verum/keys -cf - . > "$dump/data-protection.tar"
tar -tf "$dump/data-protection.tar" >/dev/null

# O Restic só confirma o snapshot quando o comando que transmite o arquivo termina com sucesso.
restic backup --tag verum --stdin-filename verum.tar --stdin-from-command -- \
  tar -cf - -C "$dump" verum.dump keycloak.dump SHA256SUMS data-protection.tar -C "$root" config state
