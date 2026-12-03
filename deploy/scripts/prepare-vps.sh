#!/usr/bin/env bash
set -Eeuo pipefail
umask 077
root="${1:-/opt/verum}"
[[ "$root" =~ ^/[a-zA-Z0-9/_-]+$ && "$root" != "/" ]] || { echo "Diretório inválido" >&2; exit 1; }
docker compose version >/dev/null
mkdir -p "$root/config" "$root/releases" "$root/state" "$root/locks"

prepare_network() {
  local name="$1" subnet="$2" ip_range="${3:-}" actual
  local options=(--driver bridge --subnet "$subnet")
  [[ -z "$ip_range" ]] || options+=(--ip-range "$ip_range")
  if ! docker network inspect "$name" >/dev/null 2>&1; then
    docker network create "${options[@]}" "$name" >/dev/null
  fi
  # A serialização JSON representa um prefixo não configurado como string vazia no Docker 29.
  actual="$(docker network inspect "$name" --format '{{.Driver}} {{.Internal}} {{(index .IPAM.Config 0).Subnet}} {{json (index .IPAM.Config 0).IPRange}}')"
  if [[ "$actual" != "bridge false $subnet \"$ip_range\"" ]]; then
    printf 'Rede %s: esperado bridge false %s "%s"; encontrado %s.\n' "$name" "$subnet" "$ip_range" "$actual" >&2
    exit 1
  fi
}

prepare_network verum "${VERUM_BACKEND_SUBNET:-172.30.0.0/24}"
prepare_network verum-ingress "${VERUM_INGRESS_SUBNET:-172.30.1.0/24}" "${VERUM_INGRESS_IP_RANGE:-172.30.1.128/25}"
echo "Diretórios e rede preparados. Preencha os arquivos de configuração antes de implantar."
