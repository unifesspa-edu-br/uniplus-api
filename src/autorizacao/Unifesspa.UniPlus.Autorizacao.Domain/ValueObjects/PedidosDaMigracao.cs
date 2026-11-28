namespace Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;

/// <summary>Uma decisão pedida sobre uma concessão; a decisão nula ou que não é migrar nem recusar é inválida.</summary>
public sealed record ItemDoEnvio(Guid ConcessaoId, ResultadoDaMigracao? Decisao);

/// <summary>A decisão que veio sem concessão: a posição dela no pedido e a decisão, que é conferida como as demais.</summary>
public sealed record ItemSemConcessao(int Posicao, ResultadoDaMigracao? Decisao);

/// <summary>
/// O envio de decisões da gestão de acessos: uma decisão por concessão e a confirmação de que recusar revoga. A decisão que
/// veio sem concessão não está em <paramref name="Itens"/>: está em <paramref name="SemConcessao"/>, com a posição no pedido.
/// </summary>
public sealed record PedidoDoEnvio(
    IReadOnlyList<ItemDoEnvio> Itens, bool ConfirmouExclusao, IReadOnlyList<ItemSemConcessao>? SemConcessao = null);

/// <summary>A decisão sobre a concessão retida, que outra pessoa toma depois do envio de decisões.</summary>
public sealed record PedidoDaRetida(Guid ConcessaoId, ResultadoDaMigracao? Decisao, bool ConfirmouExclusao);

/// <summary>A remessa do Representante do controlador: uma ou várias concessões que aguardam a etapa de proteção de dados.</summary>
public sealed record PedidoDaEtapaDaProtecao(
    IReadOnlyList<ItemDoEnvio> Itens, bool ConfirmouExclusao, IReadOnlyList<ItemSemConcessao>? SemConcessao = null);

/// <summary>O que uma pessoa decidiu sobre uma concessão e em que etapa, para a trilha.</summary>
/// <param name="Envio">O envio que produziu a decisão; nulo na decisão da retida.</param>
public sealed record DecisaoHumana(
    EtapaDaMigracao Etapa, ResultadoDaMigracao Resultado, AutoriaDaVersao Autoria, EnvioDeDecisoesDaRevisao? Envio);

/// <summary>Quem encerra a revisão antes do prazo e por quê.</summary>
public sealed record EncerramentoManual(AutoriaDaVersao Autoria, string? Motivo);
