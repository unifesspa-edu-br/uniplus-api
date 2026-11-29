namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// Snapshot de uma <c>FaseCanonica</c> que o Módulo Seleção congela por valor ao
/// registrá-la no cronograma de um processo (snapshot-copy desacoplado, ADR-0061):
/// guarda a identidade de origem e os atributos vigentes no momento do
/// congelamento — imune a edições posteriores no cadastro vivo de Configuração.
/// </summary>
/// <remarks>
/// <b>Revisão declarada (story #851).</b> Versões anteriores deste snapshot não
/// congelavam <c>AgrupaEtapas</c> ("é atributo do cadastro vivo, não do
/// snapshot"). Essa decisão foi revista: o gate de avaliação × etapa é
/// bicondicional (uma fase que agrupa etapas existe se e somente se há etapa
/// pontuada) e o bloco congelado da versão publicada precisa ser autossuficiente
/// — ler o cadastro vivo em runtime para decidir esse gate violaria o
/// congelamento de parâmetros por edital (congelamento dos parâmetros na publicação, UNI-REQ-0019). <c>AgrupaEtapas</c> passa a ser
/// congelado como qualquer outro atributo desta lista.
/// </remarks>
/// <param name="OrigemId">Id (Guid v7) da fase viva de origem, no momento do congelamento.</param>
/// <param name="Codigo">Código canônico congelado (ex.: "HOMOLOGACAO_INSCRICOES").</param>
/// <param name="AgrupaEtapas">Sinalizador de agrupamento de etapas pontuadas congelado.</param>
/// <param name="PermitePedidoDeReenvio">Se, nas fases deste tipo, quem analisa um documento pode pedir que a pessoa candidata o reenvie; valor congelado.</param>
/// <param name="ColetaInscricao">Sinalizador de coleta de inscrição congelado.</param>
/// <param name="ColetaSolicitacaoIsencao">Sinalizador de coleta da solicitação de isenção congelado.</param>
/// <param name="OrganizadaEmChamadas">Sinalizador de fase organizada em chamadas congelado.</param>
/// <param name="OrigemData">Origem da data congelada (token; "NO_EDITAL" ou "NA_EXECUCAO").</param>
public sealed record FaseCanonicaSnapshot(
    Guid OrigemId,
    string Codigo,
    bool AgrupaEtapas,
    bool PermitePedidoDeReenvio,
    bool ColetaInscricao,
    bool ColetaSolicitacaoIsencao,
    bool OrganizadaEmChamadas,
    string OrigemData);
