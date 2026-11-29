namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// DTO read-only de <c>FaseCanonica</c> para consumo cross-módulo via
/// <see cref="IFaseCanonicaReader"/> (ADR-0056). Expõe a fase viva que o Módulo
/// Seleção lê ao montar o cronograma de um processo, antes de congelar por valor
/// (snapshot-copy, ADR-0061). O <c>OrigemData</c> é exposto como token
/// textual (UPPER_SNAKE).
/// </summary>
/// <param name="Id">Identificador único (Guid v7 — ADR-0032).</param>
/// <param name="Codigo">Código canônico, chave natural da fase (ex.: "AVALIACAO").</param>
/// <param name="Nome">Rótulo de apresentação.</param>
/// <param name="Descricao">Descrição livre opcional.</param>
/// <param name="AgrupaEtapas">Verdadeiro apenas para a fase de avaliação (agrupa Etapas pontuadas).</param>
/// <param name="PermitePedidoDeReenvio">Se, nas fases deste tipo, quem analisa um documento pode pedir que a pessoa candidata o reenvie.</param>
/// <param name="BaseLegal">Base legal opcional.</param>
/// <param name="ColetaInscricao">Se a fase coleta inscrição (decide o piso mínimo quando a origem é inscrição própria).</param>
/// <param name="ColetaSolicitacaoIsencao">Se a fase abre o período em que o candidato pede isenção da taxa.</param>
/// <param name="OrganizadaEmChamadas">Se a fase se repete em chamadas; o edital exige nela ao menos um formulário obrigatório.</param>
/// <param name="OrigemData">Quando a data da fase é fixada (token; "NO_EDITAL" ou "NA_EXECUCAO").</param>
public sealed record FaseCanonicaView(
    Guid Id,
    string Codigo,
    string Nome,
    string? Descricao,
    bool AgrupaEtapas,
    bool PermitePedidoDeReenvio,
    string? BaseLegal,
    bool ColetaInscricao,
    bool ColetaSolicitacaoIsencao,
    bool OrganizadaEmChamadas,
    string OrigemData);
