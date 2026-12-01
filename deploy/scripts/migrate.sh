#!/usr/bin/env bash
set -Eeuo pipefail
: "${ConnectionStrings__PostgreSQL:?Configure a conexão PostgreSQL de destino}"

bundle_dir=''
cleanup_bundle() {
  [[ -z "$bundle_dir" ]] || find "$bundle_dir" -depth -delete
}
trap cleanup_bundle EXIT

for module in Contas Catalogo Ofertas Busca Radar Notificacoes Acesso Assinaturas; do
  echo "Aplicando migrations: $module"
  # O tmpfs precisa acomodar apenas o bundle em execução.
  bundle_dir="$(mktemp -d /tmp/verum-ef-bundle-XXXXXXXX)"
  DOTNET_BUNDLE_EXTRACT_BASE_DIR="$bundle_dir" "/app/$module"
  cleanup_bundle
  bundle_dir=''
done
