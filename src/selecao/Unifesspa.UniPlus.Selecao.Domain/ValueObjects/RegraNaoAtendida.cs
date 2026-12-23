namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Regra de documento ou grupo de alternativas que a pessoa candidata não atendeu.</summary>
/// <param name="OcorrenciaId">A ocorrência do grupo do formulário, quando a regra se repete.</param>
/// <param name="AlternativasNaoAtendidas">
/// Os documentos do grupo de alternativas que faltam nesta ocorrência, inclusive os dos grupos contidos ainda não atendidos e os que falta
/// dado para saber se se aplicam. Ficam de fora os que não se aplicam e os que aguardam dados de outra fase. Vazia na regra de documento.
/// </param>
public sealed record RegraNaoAtendida(
    RegraDeComprovacao Regra, SituacaoDaComprovacao Situacao, string? OcorrenciaId, IReadOnlyList<DocumentoExigido> AlternativasNaoAtendidas)
{
    /// <summary>
    /// A consequência declarada decide se a falta muda o resultado; sem declaração, decide a obrigatoriedade (ADR-0179).
    /// O grupo de alternativas sem declaração conta quando falta alguma alternativa obrigatória.
    /// </summary>
    public bool ContaParaOResultado() => Regra.Forma switch
    {
        FormaDeComprovacao.Documento => Regra.DocumentoExigido!.DeterminaResultado(),
        FormaDeComprovacao.QuantidadeMinimaDeItens => Regra.ConsequenciaDoDescumprimento is { } consequencia
            ? consequencia.MudaOResultado() : AlternativasNaoAtendidas.Any(static documento => documento.Obrigatorio),
        _ => false,
    };
}
