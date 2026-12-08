namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Um documento do conjunto padrão que o modelo exige do processo (UNI-REQ-0026): o tipo do catálogo e
/// o tipo de fase pelos códigos, que o processo resolve ao aplicar o modelo, as condições sobre dados
/// que o tornam exigido (ausentes, vale para todo candidato) e o indeferimento, que diz se é obrigatório,
/// a consequência de o candidato não o apresentar e as bases legais, e os requisitos, que dizem o prazo de
/// emissão e a validade escolhidos para ele. É sempre do formulário do próprio modelo. Com <paramref name="PorOpcao"/>,
/// o processo recebe uma exigência por opção ofertada, cada uma condicionada à declaração dela.
/// </summary>
public sealed record DocumentoExigidoDoModelo(
    string FaseCodigo,
    string TipoDocumentoCodigo,
    PredicadoDnf? Quando,
    IndeferimentoDoDocumentoDoModelo Indeferimento,
    RequisitosDoDocumentoDoModelo Requisitos,
    ExigenciaPorOpcao? PorOpcao = null)
{
    /// <summary>Os dados que as condições do documento citam, inclusive o das opções que o multiplicam.</summary>
    public IReadOnlyCollection<string> DadosCitados =>
        PorOpcao is null
            ? Quando?.DadosCitados ?? []
            : [.. (Quando?.DadosCitados ?? []).Append(PorOpcao.DadoCodigo).Distinct(StringComparer.Ordinal)];

    /// <summary>A condição que torna o documento exigido, com o caminho do campo dela na entrada.</summary>
    public IReadOnlyList<PredicadoNaEntrada> Predicados() => PredicadosNaEntrada(Quando);

    /// <summary>O caminho e a condição disponíveis na entrada.</summary>
    public static IReadOnlyList<PredicadoNaEntrada> PredicadosNaEntrada(PredicadoDnf? predicado) => [new("quando", predicado)];

    /// <summary>O que o documento vincula no catálogo: o dado das opções que o multiplicam e os que a condição cita, com os valores dela.</summary>
    public VinculosDeDados Vinculos() => VinculosDeDados.De(
        PorOpcao is null ? [] : [PorOpcao.DadoCodigo],
        Quando?.Clausulas.SelectMany(static c => c.Condicoes).Select(static c => (c.Dado, c.Valor)) ?? []);
}
