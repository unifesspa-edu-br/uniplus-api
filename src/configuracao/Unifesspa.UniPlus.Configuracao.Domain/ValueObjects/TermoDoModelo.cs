namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Um termo exigido pelo modelo: a versão do catálogo escolhida e as condições de exibição e de obrigatoriedade.</summary>
public sealed record TermoDoModelo(string Codigo, int Ordem, Guid TermoId, Guid VersaoId, ExibicaoEObrigatoriedade Regras)
{
    public IReadOnlyCollection<string> DadosCitados => Regras.DadosCitados;

    /// <summary>A exibição e a obrigatoriedade do termo, cada uma com o caminho do campo dela na entrada.</summary>
    public IReadOnlyList<PredicadoNaEntrada> Predicados() => PredicadosNaEntrada(Regras.Exibicao, Regras.Obrigatoriedade.Predicado);

    /// <summary>Os caminhos e condições disponíveis na entrada.</summary>
    public static IReadOnlyList<PredicadoNaEntrada> PredicadosNaEntrada(PredicadoDnf? exibicao, PredicadoDnf? obrigatoriedade) =>
    [
        new($"{TermoExigidoInput.CaminhoDasRegras}.exibicao", exibicao),
        new($"{TermoExigidoInput.CaminhoDasRegras}.obrigatoriedade.predicado", obrigatoriedade),
    ];
}
