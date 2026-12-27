namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Publicacoes.Contracts;

/// <summary>
/// A declaração do ato, a data e o assinante dele já sem lacuna e os valores conferidos que serão registrados na mesma
/// publicação.
/// </summary>
internal sealed record AtoAPublicar(
    IDadosDoAtoPublicado Dados,
    DateOnly DataDoAto,
    string Assinante,
    ProcessoDivulgadoConferido Processo,
    TipoAtoPublicadoView Tipo,
    DocumentosDoAtoConferidos Documentos,
    DateTimeOffset PublicadoEm,
    PublicacaoDoItemDoEdital? PublicacaoDoItem = null,
    string? PoliticaConfirmadaPorContaId = null)
{
    /// <summary>O prazo de recurso que a publicação abre; nulo quando o ato não abre prazo.</summary>
    public PrazoAAbrir? Prazo { get; init; }

    /// <summary>O que sustenta cada resultado que o ato publica; vazio quando o ato não publica o preliminar de uma chamada.</summary>
    public IReadOnlyList<ResultadoAPublicar> Resultados { get; init; } = [];

    /// <summary>Os atos preliminares reunidos pelo definitivo.</summary>
    public IReadOnlyList<Guid> PreliminaresDoDefinitivo { get; init; } = [];

    public IReadOnlyList<JulgamentoComposto> JulgamentosCompostos { get; init; } = [];

    /// <summary>As convocações de quem não concluiu o envio, cujo resultado o ato publica sem parecer.</summary>
    public IReadOnlyList<ConvocacaoDaChamada> SemEnvio { get; init; } = [];

    /// <summary>
    /// A sigla do órgão em nome de quem o ato sai: a unidade administradora do processo ou, no item previsto, a unidade da
    /// fase que o publica.
    /// </summary>
    public string Orgao { get; init; } = Processo.Orgao;

    /// <summary>O cálculo que a primeira publicação do item leva; nulo quando ela não exige cálculo e na correção.</summary>
    public CalculoAPublicar? Calculo { get; init; }

    /// <summary>O cálculo da classificação que o ato corrigido publicou e a correção repete; nulo quando não há o que repetir.</summary>
    public PublicacaoDoCalculo? CalculoDoAtoCorrigido { get; init; }
}

internal sealed record JulgamentoComposto(Guid InscricaoId, Guid JulgamentoId);
