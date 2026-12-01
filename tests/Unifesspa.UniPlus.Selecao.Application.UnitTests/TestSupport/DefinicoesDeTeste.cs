namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Respostas admitidas para o teste que mexe no agregado sem montar a versão do formulário.</summary>
internal static class DefinicoesDeTeste
{
    public static RespostasAdmitidas Das(IReadOnlyDictionary<string, JsonElement> respostas) => new(
        respostas.ToDictionary(
            static r => r.Key,
            static r => new DefinicaoDaResposta(
                r.Value.ValueKind is JsonValueKind.True or JsonValueKind.False ? TipoDoValorDeResposta.SimOuNao : TipoDoValorDeResposta.Texto,
                Multivalorado: false,
                Identificador: false),
            StringComparer.Ordinal),
        respostas.Keys.ToHashSet(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);

    public static Dictionary<string, DefinicaoDaResposta> Nenhuma() => new(StringComparer.Ordinal);
}
