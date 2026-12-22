namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Os dados citados de uma inscrição, pelo código, e os dados calculados que ela ainda não gravou. São dado pessoal: a
/// representação em texto não os mostra.
/// </summary>
internal sealed record DadosResolvidosDaInscricao(
    IReadOnlyDictionary<string, DadoResolvido> Dados, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    public override string ToString() => nameof(DadosResolvidosDaInscricao);
}
