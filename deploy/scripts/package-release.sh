#!/usr/bin/env bash
set -euo pipefail

destination="${1:?Informe o diretório do pacote}"
service="${2:?Informe o serviço}"
digest="${3:?Informe o digest da imagem}"
migrations_digest="${4:-}"
commit="${GITHUB_SHA:?Informe o commit de origem}"
[[ "$digest" =~ ^sha256:[a-f0-9]{64}$ && "$commit" =~ ^[a-f0-9]{40}$ ]]

case "$service" in
  api|worker-descoberta|worker-radar)
    [[ "$migrations_digest" =~ ^sha256:[a-f0-9]{64}$ ]]
    install -D -m 0644 deploy/migrations/compose.yaml "$destination/deploy/migrations/compose.yaml"
    ;;
  keycloak) [[ -z "$migrations_digest" ]] ;;
  *) echo "Serviço fora do deploy automático: $service" >&2; exit 1 ;;
esac

install -D -m 0644 "deploy/$service/compose.yaml" "$destination/deploy/$service/compose.yaml"
install -D -m 0644 deploy/scripts/deploy-service.sh "$destination/deploy/scripts/deploy-service.sh"
printf '%s\n' "$service" "$commit" "$digest" "$migrations_digest" > "$destination/release.txt"
