# Deploy independente do Verum

O destino inicial é uma VPS Linux x86_64 com Docker Engine e Compose. O [runbook do Verum](operacao.md) registra o orçamento de recursos para uma Hostinger KVM 2, a configuração de entrada do Verum, a validação e a recuperação. A operação da VPS e a configuração do proxy compartilhado ficam sob responsabilidade da infraestrutura do host.

## Unidades de implantação

| Unidade       | Imagem GHCR       | Build                              | Deploy                                                |
| ------------- | ----------------- | ---------------------------------- | ------------------------------------------------------ |
| Frontend      | web               | Frontend CI, após testes/auditoria | Integração Git do Cloudflare Pages ou Deploy Frontend  |
| API           | api               | Backend CI                         | Automático por coleta ou Deploy API                    |
| Descoberta    | worker-descoberta | Backend CI                         | Automático por coleta ou Deploy Worker Descoberta      |
| Radar         | worker-radar      | Backend CI                         | Automático por coleta ou Deploy Worker Radar           |
| Keycloak      | keycloak          | Keycloak CI                        | Automático por coleta ou Deploy Keycloak               |
| Migrations EF | migrations        | Backend CI                         | Antes do serviço backend ou Deploy Migrations         |

Cada aplicação possui manifesto próprio. Uma implantação usa compose up --no-deps somente no serviço escolhido; não derruba os demais projetos. Não há container_name fixo, imagem latest da aplicação, segredos no build ou migrations na inicialização das réplicas. Bibliotecas internas .NET continuam distribuídas com os executáveis, sem deploy individual.

Mudanças comuns do backend validam a solução e geram imagens separadas dos três executáveis e das migrations. Os targets publicam cada executável individualmente, compartilhando cache e runtime quando possível. O frontend e o Keycloak possuem builds próprios. Uma falha em um target backend não cancela os demais targets, mas seu próprio deploy depende de uma imagem válida.

## Como funciona o GitHub Actions

PRs validam código e construção das imagens, sem publicar ou acessar a VPS. Em main, depois dos testes, o CI publica no GitHub Container Registry usando GITHUB_TOKEN. O GHCR não exige criar um registry separado: os pacotes aparecem no GitHub. O primeiro build cria cada pacote. Permita que o repositório escreva seus próprios packages; pacotes existentes precisam conceder acesso a este repositório.

A referência fica no resumo do job e em ghcr.io/OWNER/REPOSITORY/SERVICE:sha-COMMIT. As releases de produção usam o digest SHA-256 da imagem. Os deploys manuais em Actions continuam disponíveis por aplicação, com proteção do GitHub Environment.

### Deploy automático sem SSH

O Pages publica o frontend integrado à branch `main`. Ative as verificações obrigatórias no GitHub antes de permitir merge para que a integração Git do Pages receba código validado. Para API, Descoberta, Radar e Keycloak, os workflows da `main` publicam artefatos de produção com as referências imutáveis e os manifestos do mesmo commit. PRs executam as verificações no GitHub. Qualquer ambiente de preview no Pages deve usar configuração própria.

A VPS consulta os artefatos em conexões HTTPS de saída. Nenhum runner do GitHub executa código de PR na VPS. O serviço reconhece somente os workflows Backend CI e Keycloak CI do repositório configurado, com origem na `main`. Ele verifica o hash do artefato e usa o executor de deploy com as travas existentes. Uma migration bem-sucedida fica registrada pelo digest e não é reaplicada pelo próximo consumidor da mesma release. Uma falha de imagem de uma aplicação não impede a publicação de outra que tenha sido construída com sucesso. As imagens automáticas devem estar disponíveis para pull público no GHCR.

#### Habilitar na VPS

1. Proteja a branch `main` e confira o acesso de escrita aos workflows e pacotes. Crie um token do GitHub de escopo restrito ao repositório Verum, com **Actions: Read-only**, e guarde-o como credencial de root em `/etc/verum/github-actions.token` com modo `600`. A credencial tem prazo de expiração e precisa de renovação. Os arquivos de configuração dos serviços devem existir em `/opt/verum/config`.

   ```bash
   sudo install -d -m 0700 /etc/verum
   sudo bash -c '
     set -e
     umask 077
     read -rsp "Token GitHub (Actions: Read-only): " token
     printf "\n"
     test -n "$token"
     printf "%s\n" "$token" > /etc/verum/github-actions.token
   '
   ```

2. Com o conteúdo aprovado da `main` disponível na VPS, abra o terminal na raiz desse checkout ou pacote e instale a automação uma única vez. A lista de exemplo ativa API, Descoberta e Keycloak. Inclua `worker-radar` em `VERUM_DEPLOY_SERVICES` somente após preparar o runtime desse worker.

   ```bash
   sudo install -d -m 0750 /opt/verum/automation
   sudo install -m 0644 deploy/scripts/pull-releases.py /opt/verum/automation/pull-releases.py
   sudo install -m 0600 deploy/config/pull-releases.env.example /opt/verum/config/pull-releases.env
   sudo install -m 0644 deploy/systemd/verum-pull-releases.{service,timer} /etc/systemd/system/
   sudo systemd-analyze verify /etc/systemd/system/verum-pull-releases.{service,timer}
   sudo systemctl daemon-reload
   sudo systemctl start verum-pull-releases.service
   sudo journalctl -u verum-pull-releases.service -n 50 --no-pager
   sudo systemctl enable --now verum-pull-releases.timer
   sudo systemctl list-timers verum-pull-releases.timer
   ```

3. Confira o primeiro deploy pelos logs da unidade e pelos checks do serviço e do frontend. A primeira execução pode aplicar o artefato elegível mais recente já publicado. Depois, o timer consulta novas releases a cada dois minutos, contados a partir do fim da execução anterior.

O GitHub mostra o build e a publicação. O resultado da aplicação fica no journal da VPS e em `/opt/verum/state/pull-releases.json`. Uma falha de rollout fica registrada por artefato. Após corrigir o motivo, reexecute o job de imagem na `main` ou publique outra release. Para suspender novas coletas, execute `sudo systemctl disable --now verum-pull-releases.timer`. Confira a unidade de serviço antes de um rollback manual para aguardar qualquer deploy em andamento.

A entrega imediata usa o mesmo contrato de fila. Atualize primeiro o Worker Descoberta e, depois de atualizar a API e o frontend, habilite `Busca__EntregaImediataHabilitada=true` no ambiente da API. A opção começa desabilitada no exemplo de produção para permitir atualização independente dos serviços. Em um rollback do worker, desabilite a opção e deixe o worker atual terminar as buscas em atualização antes de voltar à imagem anterior.

O timer atualiza os containers selecionados. Alterações no próprio coletor ou em sua unidade systemd exigem atualizar os arquivos instalados e validar a unidade. Os bancos, o proxy, as redes e os arquivos de configuração do host têm operação própria. Upgrades do Keycloak podem alterar seu banco e seguem o procedimento de recuperação do runbook.

### Deploy manual por SSH

Para manter o caminho manual por GitHub Actions, configure o Environment production e, se disponível no seu plano GitHub, revisores para produção. O deploy rejeita execução fora de main. No Environment, configure:

| Secret          | Valor                                                                            |
| --------------- | -------------------------------------------------------------------------------- |
| VPS_HOST        | IP ou hostname da VPS                                                            |
| VPS_USER        | Usuário Linux dedicado ao deploy                                                 |
| VPS_SSH_KEY     | Chave SSH privada desse usuário                                                  |
| VPS_KNOWN_HOSTS | Chave de host SSH verificada fora do pipeline, incluindo porta quando não for 22 |

Variáveis opcionais: VPS_PORT (22) e VPS_ROOT (/opt/verum). Não use ssh-keyscan durante o deploy para confiar automaticamente na primeira resposta. Confirme o fingerprint pelo painel/console confiável da VPS antes de cadastrar known_hosts.

A chave do deploy deve ser exclusiva deste repositório. O usuário precisa escrever em VPS_ROOT e executar Docker; acesso ao daemon Docker equivale a privilégios administrativos da máquina. Não use essa chave em jobs de PR. O token efêmero do GitHub é enviado pelo SSH para autenticar o pull no GHCR e o arquivo Docker de autenticação é removido ao final; não é necessário guardar um PAT permanente na VPS.

Os arquivos de ambiente ficam somente na VPS. O workflow não envia credenciais de banco nem SMTP, e não substitui os arquivos de configuração durante a implantação.

## Preparar a primeira VPS

1. Instale Docker Engine, o plugin Docker Compose, Bash, flock e tar. Crie o usuário de deploy, configure sua chave e dê a ele um diretório próprio /opt/verum.
2. Copie este repositório ou seus arquivos deploy para a VPS. Execute `bash deploy/scripts/prepare-vps.sh /opt/verum` com o usuário de deploy. O script cria diretórios, a rede de dados `verum` e a rede `verum-ingress` com IP reservado para o Caddy. Revise possíveis conflitos de subnets antes de preparar a VPS.
3. Copie os exemplos de deploy/config para /opt/verum/config, removendo apenas o sufixo .example. Preencha todas as senhas/domínios e revise os arquivos; CHANGE_ME é apenas um marcador. Mantenha arquivos .env com permissão 600 e diretório config com 700. Defina também `export VERUM_CONFIG_DIR=/opt/verum/config` na sessão usada pelos comandos Compose. O arquivo público web.configuracao.json precisa de permissão 644 para ser lido pelo Nginx sem root.
4. Aponte os registros DNS A/AAAA dos hosts do frontend e do SSO para a VPS. Abra somente SSH restrito, HTTP 80 e HTTPS 443; banco, Redis, RabbitMQ, API e Keycloak não são publicados diretamente.
5. Inicie as dependências com docker compose --env-file /opt/verum/config/infra.env -p verum-infra -f deploy/infra/compose.yaml up -d --wait. Use senhas fortes diferentes por serviço. A identidade possui PostgreSQL e volume próprios.
6. Execute os CIs em main para publicar as imagens e obtenha seus digests.
7. Implante Keycloak com sua ação própria. O deploy garante a criação inicial de seu PostgreSQL, sem recriá-lo nos upgrades. A imagem exige HTTPS. Cadastro dispensa confirmação por e-mail e recuperação por e-mail fica desabilitada neste MVP. O import inicial cria o realm apenas quando ele ainda não existe.
8. Implante API e workers, informando também o digest da imagem migrations da mesma release. Implante o frontend. Os pacotes pagos e a IA continuam desabilitados até sua configuração específica.
9. Em uma VPS dedicada ao Verum, inicie a entrada HTTPS com `docker compose --env-file /opt/verum/config/edge.env -p verum-edge -f deploy/edge/compose.yaml up -d`. Em uma VPS compartilhada, configure o proxy da VPS para encaminhar ao Verum pela rede `verum-ingress`. Consulte [os requisitos do Verum para a entrada HTTP](operacao.md#redes-e-entrada-http).

O mesmo endereço público do frontend é usado pela API, preservando cookies e chamadas relativas `/api` sem CORS adicional. O Angular lê a configuração pública montada em runtime. Mantenha `HEALTHCHECK_HOST` igual ao host permitido da API. API e Keycloak confiam apenas no IP reservado do proxy. Se mudar o endereço, alinhe `ReverseProxy__KnownNetworks__0` e `KC_PROXY_TRUSTED_ADDRESSES` conforme o [runbook](operacao.md).

A API persiste as chaves de Data Protection em volume próprio, preservando o cookie de visitante entre atualizações. Não remova volumes durante o deploy. Em várias VPS, as chaves precisam de armazenamento compartilhado e protegido; um volume local não atende a vários hosts.

## Migrations e compatibilidade

As migrations são bundles EF Core em imagem própria, sem instalar SDK no servidor. Cada deploy de API/worker exige o digest das migrations da mesma release. O executor usa uma trava de arquivo comum na VPS; se esse digest já foi aplicado com sucesso, não reaplica. O comando de migração também pode ser executado pela ação Deploy Migrations, antes de qualquer aplicação.

Para a alteração de cota, aplique a migration de Acesso antes de atualizar API e Worker Descoberta para a mesma release. A coluna aceita registros legados como consumos já confirmados.

Cada contexto mantém seu schema e histórico; não existe uma transação única entre todos os schemas durante a atualização. Em falha, o serviço escolhido não é atualizado, o marcador não é gravado e a execução seguinte retoma as migrations faltantes. Não são executadas migrations Down automaticamente.

Mudanças de banco e contratos de mensagens devem seguir expandir/migrar/remover: versões antiga e nova podem coexistir durante o deploy independente. Uma remoção de coluna ou mudança incompatível exige plano específico; as travas não tornam uma mudança destrutiva compatível.

## Operação e limites

Os manifests usam imagens por digest, volumes de dados, recursos limitados e logs com rotação. Frontend, API e workers usam usuário sem root, filesystem somente leitura e diretório temporário separado. Keycloak usa sua imagem otimizada oficial, sem permissões Linux adicionais. Seu runtime não é marcado read-only porque o import inicial e arquivos de execução do produto necessitam escrita.

Os workers contêm somente Chromium e suas dependências Linux na versão correspondente ao NuGet; o SDK não vai para o runtime. O health check do worker confirma o processo, não a conexão do consumidor, o atraso da fila ou o sucesso de um scraper. Não confunda isso com observabilidade completa. Workers precisam de espaço em memória compartilhada e o sandbox Chromium não foi habilitado automaticamente; os perfis de isolamento devem ser avaliados conforme o kernel da VPS, sem adicionar SYS_ADMIN ou privileged para contornar falhas.

A primeira versão usa uma VPS e recria o container escolhido, podendo haver breve indisponibilidade desse serviço. Deploy independente não significa zero downtime ou alta disponibilidade. API e workers podem ter réplicas quando necessário; a capacidade depende de memória, CPU, conexões PostgreSQL, broker e provedores. Os limites são tetos, não reservas; meça a carga antes de ajustar ou escolher o plano da VPS.

O exemplo de Descoberta habilita Amazon, KaBuM, Kalunga, Decathlon, MadeiraMadeira e Nagem. Em instalações existentes, atualize a lista `Busca__Lojas__*` do worker para habilitar os novos perfis. Carrefour respondeu com bloqueio na carga local de 29/10/2026 e ficou fora da lista de produção. Seu perfil permanece disponível para revalidação explícita; não contorne CAPTCHA nem trate bloqueio como ausência de produto. Revalide todas as fontes no IP da VPS antes da abertura pública.

O estado da última implantação fica em `/opt/verum/state/SERVICE.current` e a anterior em `SERVICE.previous`. Quando o novo container falha na validação, o deploy tenta voltar ao digest e manifesto da última release saudável, mantém o resultado do job como falha e preserva o schema aplicado. Isso exige arquivos de release preservados e migrations compatíveis com a versão anterior. Keycloak pode alterar seu banco durante upgrades e segue recuperação manual. O [runbook](operacao.md) descreve o rollback e a validação.

Não há deploy automático do banco, do proxy ou de outra aplicação como efeito de atualizar um serviço. A única preparação automática é a migração coordenada do backend ou a criação inicial do banco próprio do Keycloak.

## Validar e ampliar

Para gerar dumps locais privados do banco da aplicação e do Keycloak, execute `VERUM_CONFIG_DIR=/opt/verum/config bash deploy/scripts/backup.sh /opt/verum/backups`. Use `deploy/scripts/backup-offsite.sh` para enviar esses dumps, as chaves de Data Protection, a configuração e o estado de deploy a um repositório Restic externo por HTTPS. Os dumps representam instantes próprios de cada banco. Veja [backup e recuperação](operacao.md#backup-e-recuperação).

Antes da primeira liberação, restaure cada dump em banco descartável com `pg_restore --exit-on-error --no-owner --no-acl`, valide migrations, contagens e login/fluxos. Nunca ensaie a restauração sobre o banco em uso. Configure a execução periódica no servidor apenas quando a infraestrutura existir; um arquivo de backup sem ensaio de restauração não comprova recuperação.

Execute bash deploy/scripts/validate.sh para validar todos os manifests com valores fictícios, sem subir containers. O CI verifica também os scripts. Builds locais usam o contexto da raiz: docker build -f src/backend/Dockerfile --target api -t verum-api:local .; os demais targets são worker-descoberta, worker-radar e migrations. Frontend e Keycloak têm Dockerfiles próprios.

Ao criar nova aplicação: inclua target/Dockerfile, manifesto, exemplos de configuração, validação CI e ação de deploy exclusiva, reaproveitando container-image.yml e deploy-vps.yml. Atualize as listas permitidas do deploy-service.sh, do workflow reutilizável, do validador e esta tabela. Essa decisão está registrada em AGENTS.md.

### Radar e SMTP

A API e o Worker Radar compartilham a política de Radar (`Radar__*`) e a habilitação do canal de e-mail. O worker recebe as credenciais SMTP em runtime; não usa o SMTP do Keycloak. Ative `Playwright__Enabled=true` no Worker Radar para renovar observações com os providers já existentes. A imagem do worker já inclui o runtime de navegador e segue com deploy independente.

Os exemplos começam com Radar e e-mail desabilitados. Antes de liberar Verum Plus: configure preços, confirme a capacidade do worker e habilite a política nos dois executáveis. Migrations de Radar/Notificações são aplicadas pelo processo de migrations existente, nunca ao subir réplicas. Veja [decisões do Radar](../docs/arquitetura.md#radar-e-notificações).
