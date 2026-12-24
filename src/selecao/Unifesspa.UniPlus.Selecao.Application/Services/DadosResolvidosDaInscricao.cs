namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Os dados citados de uma inscrição, pelo código, e os dados calculados que ela ainda não gravou. São dado pessoal: a
/// representação em texto não os mostra.
/// </summary>
internal sealed record DadosResolvidosDaInscricao(
    IReadOnlyDictionary<string, DadoResolvido> Dados, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    /// <summary>As respostas pedidas à parte, como foram gravadas fora de grupo; a que a pessoa não deu não consta.</summary>
    internal IReadOnlyDictionary<string, JsonElement> RespostasDiretas { get; init; } = FrozenDictionary<string, JsonElement>.Empty;

    /// <summary>O formulário avaliado, com os dados de cada ocorrência dos grupos; a resolução de muitas inscrições juntas não o retém.</summary>
    /// <exception cref="InvalidOperationException">O formulário avaliado não foi retido.</exception>
    [AllowNull]
    internal AvaliacaoFormulario FormularioAvaliado
    {
        get => field ?? throw new InvalidOperationException("O formulário avaliado da inscrição não foi retido.");
        init;
    }

    public override string ToString() => nameof(DadosResolvidosDaInscricao);
}
