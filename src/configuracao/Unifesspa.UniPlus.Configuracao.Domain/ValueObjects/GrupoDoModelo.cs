namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Um grupo repetível do modelo (ADR-0138, UNI-REQ-0146): a lista de ocorrências de um mesmo conjunto
/// de campos de dados de membro, como a composição familiar, com as ocorrências admitidas — mínimo, máximo
/// e se o próprio candidato é um dos membros — e a exibição e a obrigatoriedade do grupo. A seção é a do
/// grupo; os campos não declaram seção própria.
/// </summary>
public sealed record GrupoDoModelo(
    string Codigo,
    int Ordem,
    string? PaginaCodigo,
    string Rotulo,
    OcorrenciasDoGrupo Ocorrencias,
    ExibicaoEObrigatoriedade Regras,
    IReadOnlyList<ItemDoModelo> Subitens)
{
    /// <summary>Os dados que as regras do próprio grupo citam — a exibição e a obrigatoriedade.</summary>
    public IReadOnlyCollection<string> DadosCitados => Regras.DadosCitados;

    /// <summary>A exibição e a obrigatoriedade do grupo, cada uma com o caminho do campo dela na entrada.</summary>
    public IReadOnlyList<PredicadoNaEntrada> Predicados() => PredicadosNaEntrada(Regras.Exibicao, Regras.Obrigatoriedade.Predicado);

    /// <summary>Os caminhos e condições disponíveis na entrada.</summary>
    public static IReadOnlyList<PredicadoNaEntrada> PredicadosNaEntrada(PredicadoDnf? exibicao, PredicadoDnf? obrigatoriedade) =>
    [
        new($"{GrupoColetadoInput.CaminhoDasRegras}.exibicao", exibicao),
        new($"{GrupoColetadoInput.CaminhoDasRegras}.obrigatoriedade.predicado", obrigatoriedade),
    ];
}
