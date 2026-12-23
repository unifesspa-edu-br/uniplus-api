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

    /// <summary>
    /// Se a falta desta exigência é a que muda o resultado. No grupo com consequência declarada, é a de cada alternativa que falta; sem
    /// declaração, só a das obrigatórias.
    /// </summary>
    internal bool Cobra(Guid exigenciaId, string? ocorrenciaId) => ContaParaOResultado() && NaOcorrencia(ocorrenciaId)
        && (Regra.DocumentoExigidoId == exigenciaId || AlternativasNaoAtendidas.Any(alternativa => alternativa.Id == exigenciaId
            && (alternativa.Obrigatorio || Regra.ConsequenciaDoDescumprimento is not null)));

    /// <summary>
    /// Se o documento é o da regra ou uma das alternativas que faltam. No grupo que não se repete e tem item repetido, a falta pode ser de
    /// outra ocorrência: quem pergunta confere também se o documento desta foi aceito.
    /// </summary>
    internal bool IncluiAFaltaDe(Guid exigenciaId, string? ocorrenciaId) => NaOcorrencia(ocorrenciaId)
        && (Regra.DocumentoExigidoId == exigenciaId || AlternativasNaoAtendidas.Any(alternativa => alternativa.Id == exigenciaId));

    // O grupo que não se repete reúne as exigências de todas as ocorrências dos itens dele.
    private bool NaOcorrencia(string? ocorrenciaId) => OcorrenciaId is null || OcorrenciaId == ocorrenciaId;
}
