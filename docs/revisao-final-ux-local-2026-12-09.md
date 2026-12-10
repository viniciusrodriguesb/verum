# Revisão final de UX/UI do Verum local — 9 de dezembro de 2026

## Parecer

A interface está coerente entre home, resultados, conta e autenticação. A busca tem prioridade visual, a grade está alinhada, o cabeçalho móvel oferece menu e o novo rodapé resolveu a navegação institucional. A aprovação final ainda depende de corrigir a edição da consulta, a validação dos preços, o feedback da contratação e a orientação de retomada. Termos e Privacidade seguem como minutas.

## Cobertura

- Ambiente local em localhost:4200 e Keycloak local. Revisão visual, interação no navegador e leitura do checkout atual.
- Home medida em 320, 360, 390, 430, 500, 768, 1023, 1024, 1280 e 1440 px. Resultados em 320, 390, 500, 768, 1023, 1024, 1280 e 1440 px. Login em 320, 390, 768 e 1440 px. Cadastro em 320 e 1440 px. Conta também conferida em 320, 390, 768 e 1024 px.
- Sem rolagem horizontal global nos estados medidos. As larguras foram simuladas no navegador. Aparelhos físicos, teclado virtual, Safari e leitor de tela ficam pendentes.
- Testes de interação incluíram busca vazia, busca real, preço válido, faixa invertida, limpeza, informações de oferta, menu móvel, login local, painel de conta e pré-confirmação de plano. Cadastro conferido até o formulário. Pagamento, renovação, cancelamento real e recuperação não foram executados. Verificação direcionada do checkout executou quatro testes existentes de resultados e mapeamento, todos aprovados.

## Ajustes priorizados

| Prioridade | Evidência | Ajuste e critério de aceite |
|---|---|---|
| Alta | **Alterar produto pesquisado** no celular abriu a home com campo vazio e sem foco. | Preservar os termos e focar o campo, ou editar na própria barra. A pessoa deve poder mudar uma palavra sem redigitar todo o produto. |
| Alta | Na espera móvel, a mensagem manda retomar pelo histórico da conta. O código não oferece interface de histórico de buscas. A própria política em minuta também anuncia acesso ao histórico. | Orientar a retomada pelo link da mesma busca na sessão original e alinhar os textos institucionais com o que está disponível. Em outra aba com sessão diferente, observei uma mensagem de acesso indisponível. A cópia e retomada sob a mesma identidade ficam como aceite específico. |
| Alta | Em 390 × 844, **Escolher plano** revelou a confirmação e deixou **Ir para o pagamento** a cerca de 941 px do topo do viewport. O foco continuou em Escolher plano. | Posicionar a confirmação junto do plano ou rolar e mover o foco para ela. O usuário deve ver valor, recorrência e próximo passo imediatamente. Aplicar a mesma revisão ao cancelamento. |
| Alta | Mínimo de R$ 7.000 e máximo de R$ 5.000 exibiram “Nenhuma oferta com estes filtros”. O código também permite que valores negativos entrem na comparação. | Validar os valores junto aos campos antes de aplicar. Exibir “O preço máximo deve ser maior ou igual ao mínimo” e manter a distinção entre faixa inválida e lista sem resultados. |
| Alta para publicação comercial | Termos e Privacidade mostram “Minuta em revisão”. A política ainda informa que o canal dos titulares está em definição. Os Termos adiam a definição do procedimento de arrependimento. | Finalizar as minutas com as informações operacionais reais. Vincular as versões definitivas na etapa relevante de cadastro e contratação. |
| Média | A busca por PlayStation 5 Slim terminou com dez ofertas e aviso de resultado parcial. Os cards da amostra eram da Amazon e incluíam versões digitais, com leitor, de regiões e kits diferentes. Alguns traziam “Digital · 825 GB” ou “1 TB”; outros deixavam detalhes só no título. | Usar o mesmo dado confirmado para o filtro e para o resumo do card. Priorizar edição, capacidade e região quando mudarem a compra. Preservar o nome original para casos ambíguos. |
| Média | Faixa de preço foi útil no teste. Até R$ 5.000 reduziu de dez para uma oferta, o botão mostrou Filtros (1) e Limpar restaurou as dez. Os três botões antigos de ordenação já saíram. A amostra não exibiu opções de versão, loja ou condição. | Manter o ranking padrão e o preço. O código prevê filtros adicionais com duas ou mais opções conhecidas. Validar esse cenário com dados controlados e confirmar que a API local em execução envia os campos usados pelo frontend. |
| Média | Os cards têm altura uniforme por linha no desktop, mas o título de uma linha reserva bastante altura no celular. Ressalvas sobre preço e vendedor repetem-se em todos os cards da amostra. | Manter reticências e nome completo. Em uma coluna, reduzir espaço reservado ao título e compactar a ressalva repetida, preservando o aviso necessário perto da decisão. |
| Média | Carrossel em 390 px tem continuidade visual e aceita foco. O código usa rolagem e encaixe nativos, sem ação explícita para avançar ou voltar. | Testar gesto e teclado até o quarto plano, especialmente nos pontos em que dois ou três cards aparecem inteiros. Incluir indicação de continuidade ou controle de avanço se necessário. |
| Média | Login e cadastro Keycloak usam E-mail, identidade Verum, CTA azul e campos confortáveis. Em 320 px, o login ocupa 582 px de altura e o cadastro 905 px. O cadastro também ocupa 959 px no desktop medido. O login não apresentou recuperação de senha e o cadastro não apresentou links institucionais. | Reduzir margens verticais e unificar “Criar conta”, “Cadastre-se” e “Registre-se”. Melhorar a integração visual do botão de mostrar senha com o campo. Oferecer retorno visível ao Verum. Expor recuperação quando o fluxo de e-mail estiver pronto e incluir os links institucionais definitivos. |
| Média | Em código, a tela de conta carrega perfil, cota e assinaturas juntos. Falha em pagamentos pode ocultar informações válidas da conta. Na aba de assinatura, “Consulte a validade acima” pode apontar para informação escondida. | Conservar dados válidos e localizar os erros por seção. Mostrar a validade no próprio contexto. |
| Baixa | A home menciona a pausa do Radar junto à busca, no cartão e nos planos. O rodapé móvel ocupa 416 px a 390 px, com três links e crédito visíveis acima da barra inferior. | Manter o rodapé aprovado e reduzir repetição do Radar e a densidade comercial. Aproveitar o espaço recuperado para dar mais destaque à busca e ao benefício da conta Free. |

## O que passou na experiência visual

- **Cabeçalho:** acompanha a rolagem. Em 320 px, o menu abriu com Planos, Como funciona e Criar conta. Buscar, Radar e Entrar permaneceram acessíveis na barra inferior. Esc fechou o menu e devolveu foco ao botão.
- **Rodapé:** logo, três destinos institucionais e crédito a Vinicius Bastos. O contato demonstrativo não apareceu. Termos e Privacidade ficaram legíveis e com títulos e seções distintos.
- **Resultados:** CTA externo identifica a Amazon, informa nova aba e tem ícone externo. Detalhes incluem título completo, escala das notas, amostra e confiança. A metodologia distingue qualidade da fonte de reputação do vendedor.
- **Radar:** título direto e retorno à busca dentro da primeira dobra a 390 × 844. O estado de preparação continua claro.
- **Keycloak:** login local concluiu e abriu a conta Free. O botão de senha mudou de Exibir para Ocultar e o cadastro abriu com a mesma identidade. Os formulários não apresentaram transbordamento nas larguras inspecionadas.

## Pontos de partida no código

- Busca e filtros: `src/frontend/web/src/app/domain/busca/resultados/` e `src/frontend/web/src/app/domain/busca/processamento/processamento.html`.
- Versão e condição: resolver a diferença entre os dados usados em `resultados.ts` e o resumo independente em `cartao-oferta/cartao-oferta.ts`.
- Assinatura e estados da conta: `src/frontend/web/src/app/domain/conta/minha-conta/`.
- Carrossel: `src/frontend/web/src/app/domain/assinaturas/comparativo-planos/`.
- Páginas públicas e autenticação: `src/frontend/web/src/app/domain/institucional/` e `src/keycloak/themes/verum/login/`.

Conferir primeiro os quatro pontos operacionais de prioridade alta e repetir o percurso completo em celular. Validar pagamento e cancelamento com ambiente de teste do provedor antes de dar aceite comercial.
