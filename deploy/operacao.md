# Operação do Verum

## Decisão de arquitetura

O perfil inicial usa Docker Compose em uma Hostinger KVM 2 para tráfego baixo. API, frontend, workers e Keycloak têm deploy independente. Os dois PostgreSQL e seus volumes pertencem ao Verum, o que permite transferir a stack para uma VPS dedicada quando a carga justificar.

| Grupo | Teto de memória |
| --- | ---: |
| Caddy e frontend | 224 MiB |
| API | 512 MiB |
| Worker Descoberta e Worker Radar | 896 MiB cada |
| Keycloak e seu PostgreSQL | 1.408 MiB |
| PostgreSQL da aplicação, Redis e RabbitMQ | 1.472 MiB |
| Total dos serviços permanentes | 5.408 MiB |
| Total durante migrations, com uma execução | 6.176 MiB |

Os limites de CPU são por container e as cotas somadas superam as duas vCPU do host. Inicialmente, mantenha uma consulta Playwright por worker e monitore a fila ao subir a concorrência. O Keycloak começa com 1 GiB, abaixo dos 2 GB recomendados pelo fornecedor para pequenas instalações de produção. Valide o pico de autenticação e a importação inicial. Reserve memória para o SO, os outros projetos e o backup. [Dimensionamento do Keycloak](https://www.keycloak.org/server/containers#_specifying_different_memory_settings)

## Redes e entrada HTTP

- A rede `verum-ingress` conecta o proxy ao frontend, à API e ao Keycloak. A rede `verum` conecta API, workers, migrations, PostgreSQL da aplicação, Redis e RabbitMQ. O banco do Keycloak fica na rede `identity`, interna ao projeto.
- O endereço reservado do proxy é `172.30.1.2` e as alocações dinâmicas de `verum-ingress` ficam em `172.30.1.128/25`. Em caso de conflito, passe subnets livres em `VERUM_BACKEND_SUBNET`, `VERUM_INGRESS_SUBNET` e `VERUM_INGRESS_IP_RANGE` ao `prepare-vps.sh`. Ajuste o endereço confiável com `/32` no `api.env` e no `keycloak.env`. Para o Caddy dedicado, ajuste também `VERUM_PROXY_IP` no `edge.env`.
- Em uma VPS compartilhada, o proxy da infraestrutura termina o TLS e se conecta à rede `verum-ingress` pelo endereço reservado. As rotas do domínio do Verum são `/api/*`, `/health/live` e `/health/ready` para `verum-api:8080` e as demais para `verum-web:8080`. O domínio de autenticação encaminha para `verum-keycloak:8080`. Preserve o host público e encaminhe o protocolo e o IP do cliente conforme a cadeia de confiança da borda.

Antes de preparar as redes do Verum, confira os CIDRs em uso com `docker network ls` e `ip route`. A administração de SSH, firewall, DNS, certificados compartilhados e demais projetos fica na infraestrutura da VPS.

### Validar a entrada HTTPS do Verum

Siga a [ordem de implantação](README.md#preparar-a-primeira-vps). O Caddy em `deploy/edge` serve exclusivamente os domínios do Verum em uma instalação dedicada. Em uma VPS compartilhada, essa etapa de Compose é substituída pela configuração do proxy externo. Valide os endereços reais depois de publicar as rotas do Verum.

```bash
curl -fsS https://app.example.com/ >/dev/null
curl -fsS https://app.example.com/health/ready
curl -fsS https://auth.example.com/realms/verum/.well-known/openid-configuration >/dev/null
```

Em uma instalação dedicada, valide o `Caddyfile` com `caddy validate` dentro do container. Reaplique uma configuração anterior do Verum se a validação HTTPS ou o login falhar. Na VPS compartilhada, o rollback das rotas é feito no proxy da infraestrutura.

### Migrar a configuração anterior em uma VPS existente

Faça backup e programe uma janela. Preserve os volumes e os projetos Compose existentes. Se o RabbitMQ já tiver volume com dados, consulte o nome efetivo do host com `docker compose --env-file /opt/verum/config/infra.env -p verum-infra -f deploy/infra/compose.yaml exec -T rabbitmq hostname` **antes** da atualização e registre esse valor como `RABBITMQ_NODE_HOSTNAME` no `infra.env`. O nome do nó identifica o diretório de dados do broker. Em uma instalação nova, use `verum-rabbitmq`.

Prepare `verum-ingress`; registre a configuração anterior de API, Keycloak, frontend, Caddy e infra. Em seguida, atualize a confiança do proxy para o IP reservado, implante API, frontend e Keycloak na rede de entrada e reaplique o Caddy. Faça a atualização separada da infra e confirme a saúde dos dois bancos, do Redis e do RabbitMQ. `POSTGRES_INITDB_ARGS` ativa checksums em clusters novos. Para volumes existentes, consulte `SHOW data_checksums` e planeje qualquer conversão de forma independente, em janela com backup verificado.

Em caso de falha de rede, retorne em conjunto os manifests anteriores da borda e dos três serviços HTTP e restaure as respectivas configurações de confiança. Reaplique os serviços com os digests anteriores e valide login, `/health/ready` e frontend. Se apenas a infra falhar, restaure seu manifesto anterior e mantenha o nome anterior do nó RabbitMQ. Preserve as redes e os volumes até confirmar a estabilidade.

## Verificar capacidade e atualizar aplicações

- Registre `free -h`, `df -h`, `docker stats --no-stream` e `docker system df`. Verifique memória e CPU sob carga dos projetos juntos, durante backup, deploy e consultas Chromium. Use 80% de disco como alerta inicial e acompanhe crescimento dos volumes, imagens e banda. Separe o projeto quando houver pressão de memória persistente, CPU sustentada acima de 70% por 15 minutos junto a aumento de latência, ou atraso do RabbitMQ durante a operação dos outros projetos. Ajuste os limiares usando as medições do primeiro ambiente.
- Monitore `https://app.example.com/health/live`, `/health/ready`, o documento OIDC e a idade do último backup a partir de outra máquina. A prontidão da API inclui MassTransit quando habilitado. A verificação dos workers comprova que o processo está ativo. Para medir as filas, use `docker compose --env-file /opt/verum/config/infra.env -p verum-infra -f deploy/infra/compose.yaml exec -T rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers`.
- Nos deploys, mantenha o pacote de cada release saudável referenciado em `/opt/verum/state/SERVICE.release`. O deploy tenta reverter os executáveis, exceto Keycloak, se `up --wait` falhar. Para recuperação manual, leia `SERVICE.previous` e confira a compatibilidade do schema e da configuração. Use o workflow com o digest anterior quando o manifesto atual for compatível. Se também precisar voltar o manifesto, use o pacote da release anterior com o mesmo nome de projeto. Depois confirme a saúde do serviço e o fluxo do usuário. Para Keycloak, planeje o rollback antes do upgrade com um backup do banco e as instruções da versão.

## Backup e recuperação

O script de backup externo faz dumps lógicos verificáveis dos dois PostgreSQL e inclui as chaves de Data Protection, a configuração e os marcadores de deploy. Use um bucket externo separado por projeto, credencial de escopo restrito e autenticação por TLS. Separe a senha do repositório das credenciais S3 e mantenha as duas recuperáveis em um cofre. O backup gera dumps temporários em `/opt/verum` com acesso restrito. Mantenha capacidade de disco e avalie criptografia do disco de acordo com a classificação dos dados.

Use Restic `0.20.0`, a versão testada para o formato do arquivo e sua restauração. Use [`backup.env.example`](config/backup.env.example) para configurar o endpoint S3 por HTTPS, `RESTIC_PASSWORD_FILE` e as credenciais AWS/S3 em um `EnvironmentFile` com modo `600`, fora de `/opt/verum`. O serviço precisa ler o arquivo de senha indicado. Inicialize o repositório no bucket aprovado, com `restic init`, carregando as credenciais com segurança. Teste pelo caminho manual antes de habilitar o timer. [Configuração do Restic](https://restic.readthedocs.io/en/stable/030_preparing_a_new_repo.html)

```bash
# Sessão com RESTIC_REPOSITORY, RESTIC_PASSWORD_FILE e credenciais S3 carregadas.
bash deploy/scripts/backup-offsite.sh /opt/verum
restic snapshots --tag verum
restic check
```

Para agendar, revise o usuário e a localização do checkout em [`verum-backup.service`](systemd/verum-backup.service), preencha `/etc/verum/backup.env`, instale a unidade e o [timer](systemd/verum-backup.timer) em `/etc/systemd/system` com modo `644` e rode `sudo systemd-analyze verify /etc/systemd/system/verum-backup.service /etc/systemd/system/verum-backup.timer`. O timer inicia o backup diariamente a partir de 06h30 UTC. Execute `sudo systemctl daemon-reload`, `sudo systemctl start verum-backup.service` e `sudo systemctl enable --now verum-backup.timer`. Confira `sudo systemctl list-timers verum-backup.timer` e `sudo journalctl -u verum-backup.service -n 30`. Para desfazer a ativação, use `sudo systemctl disable --now verum-backup.timer`. Os snapshots existentes permanecem no repositório.

### Exercício de restore

Execute em ambiente descartável com configuração e credenciais restritas. Com `SNAPSHOT_ID` definido e acesso de leitura ao Restic, restaure e valide os dois dumps em PostgreSQL descartável. Use a imagem fixada pelo Compose.

```bash
set -euo pipefail
umask 077
: "${SNAPSHOT_ID:?Informe o ID do snapshot selecionado}"
restore_dir=$(mktemp -d)
restic restore "$SNAPSHOT_ID" --target "$restore_dir"
tar -xf "$restore_dir/verum.tar" -C "$restore_dir"
(cd "$restore_dir" && sha256sum -c SHA256SUMS)
tar -tf "$restore_dir/data-protection.tar" >/dev/null

image=postgres:16.15-alpine@sha256:aa6cb33cf4c19c765cefcf48d96176258800870a9a1e930ad126200f9d825139
db=$(docker run -d --rm --network none --tmpfs /var/lib/postgresql/data \
  -e POSTGRES_HOST_AUTH_METHOD=trust "$image")
trap 'docker stop "$db" >/dev/null' EXIT
for _ in {1..60}; do
  docker exec "$db" pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1 && break
  sleep 1
done
docker exec "$db" pg_isready -h 127.0.0.1 -U postgres
for name in verum keycloak; do
  docker exec "$db" createdb -U postgres "$name"
  docker exec -i "$db" pg_restore --exit-on-error --no-owner --no-acl \
    -U postgres -d "$name" < "$restore_dir/$name.dump"
  docker exec "$db" psql -U postgres -d "$name" -Atc \
    "SELECT count(*) FROM information_schema.tables WHERE table_schema NOT IN ('pg_catalog','information_schema');"
done
```

Compare as contagens de referência, registre o tempo e proteja o diretório recuperado até o descarte autorizado. No ensaio completo, reconstrua a VPS a partir do repositório, recupere os digests e reponha os arquivos de configuração. Restaure as chaves de Data Protection no volume próprio com a API parada e o proprietário do container (`1654`), depois valide login, busca e workers em ambiente isolado. Separe definições e mensagens em trânsito do RabbitMQ no plano de recuperação e confirme se algum outro volume contém dados cuja perda é inaceitável. Para uma migração planejada, pare novas escritas, drene as filas, faça uma última cópia validada e teste o destino antes de trocar DNS. Em rollback do corte, verifique se o destino aceitou escritas antes de retornar à origem.

O timer diário cobre apenas a cópia lógica. Antes da abertura pública, implante backup físico e arquivamento contínuo de WAL para ambos os clusters, defina retenção e imutabilidade no provedor, configure alertas externos e meça RPO e RTO em um ensaio completo. O backup nativo da Hostinger é uma camada adicional. A documentação consultada em 1º de dezembro de 2026 informa que o snapshot expira em um dia e que o restore sobrescreve a VPS. [Backup e snapshot da Hostinger](https://www.hostinger.com/support/1583232-how-to-back-up-or-restore-a-vps-at-hostinger/)
