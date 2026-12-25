namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Um item do formulário: o dado que ele produz e as regras do item — exibição, obrigatoriedade,
/// restrições de valor, impedimento (UNI-REQ-0145) e, no campo de texto, o formato do dado no
/// catálogo.
/// </summary>
public sealed record DefinicaoItem
{
    public DefinicaoItem(
        string dadoCodigo,
        PredicadoDnf? exibicao,
        Obrigatoriedade obrigatoriedade,
        IReadOnlyList<RestricaoValor> restricoes,
        Impedimento? impedimento = null,
        string? formato = null)
    {
        if (Violacao(dadoCodigo, formato) is { } violacao)
        {
            throw new ArgumentException(violacao, nameof(dadoCodigo));
        }
        ArgumentNullException.ThrowIfNull(obrigatoriedade);
        ArgumentNullException.ThrowIfNull(restricoes);
        DadoCodigo = dadoCodigo;
        Exibicao = exibicao;
        Obrigatoriedade = obrigatoriedade;
        Restricoes = [.. restricoes];
        Impedimento = impedimento;
        formato = ConjuntoBasicoDaInscricao.FormatoDaResposta(dadoCodigo, formato);
        Formato = formato;
        RestricoesDaResposta = DoFormatoOuDoDado(dadoCodigo, formato) is { } propria ? [.. Restricoes, propria] : Restricoes;
    }

    /// <summary>A recusa do item sem código do dado, ou cujo formato, no campo de texto, não é do catálogo.</summary>
    internal static string? Violacao(string? dadoCodigo, string? formato) =>
        string.IsNullOrWhiteSpace(dadoCodigo) ? "Um campo do formulário não tem o código do dado."
        : ConjuntoBasicoDaInscricao.FormatoDaResposta(dadoCodigo, formato) is { } daResposta ? FormatoDeTexto.Violacao(daResposta)
        : null;

    // A exigência do Gmail é do dado: vale com qualquer formato declarado, ou sem nenhum.
    private static RestricaoValor? DoFormatoOuDoDado(string dadoCodigo, string? formato) =>
        string.Equals(dadoCodigo, EnderecoDoGmail.CodigoDoDado, StringComparison.Ordinal) ? new EnderecoDoGmail()
        : formato is null ? null : new FormatoDeTexto(formato);

    public string DadoCodigo { get; }

    /// <summary>A condição de exibição do item — nula quando o item sempre aparece na página.</summary>
    public PredicadoDnf? Exibicao { get; }

    public Obrigatoriedade Obrigatoriedade { get; }

    public IReadOnlyList<RestricaoValor> Restricoes { get; }

    /// <summary>A resposta que impede a inscrição — nulo quando nenhuma impede.</summary>
    public Impedimento? Impedimento { get; }

    /// <summary>O formato do dado no catálogo, no campo de texto; nulo nos demais.</summary>
    public string? Formato { get; }

    /// <summary>O que a resposta tem de atender: as restrições declaradas e o formato do campo.</summary>
    public IReadOnlyList<RestricaoValor> RestricoesDaResposta { get; }

    internal ConferenciaDaResposta ConferirResposta(JsonElement resposta, ContextoDaResposta contexto)
    {
        (RestricaoValor Restricao, Ternario Resultado)[] avaliacoes = [.. RestricoesDaResposta
            .Select(restricao => (restricao, restricao.Avaliar(resposta, contexto)))];
        RestricaoValor[] violadas = [.. avaliacoes.Where(static avaliacao => avaliacao.Resultado == Ternario.Falso)
            .Select(static avaliacao => avaliacao.Restricao)];
        return new(Array.AsReadOnly(violadas), avaliacoes.Any(static avaliacao => avaliacao.Resultado == Ternario.Indeterminado));
    }

    internal OpcoesVigentes? OpcoesVigentes(IReadOnlyDictionary<string, DadoResolvido> dados) =>
        RestricoesDaResposta.Select(r => r.Opcoes(dados)).OfType<OpcoesVigentes>()
            .Aggregate((OpcoesVigentes?)null, static (juntas, uma) => juntas?.E(uma) ?? uma);

    internal Ternario Impedido(DadoResolvido dado, IReadOnlyDictionary<string, DadoResolvido> dados) =>
        Impedimento?.Avaliar(new Dictionary<string, DadoResolvido>(dados, StringComparer.Ordinal) { [DadoCodigo] = dado })
            ?? Ternario.Falso;

    /// <summary>
    /// Os dados citados pelas regras do próprio item, sem a exibição da página. O impedimento cita a
    /// resposta do próprio campo, que não é dependência dele: só as respostas anteriores entram.
    /// </summary>
    public IReadOnlyCollection<string> DadosCitados =>
        [.. (Exibicao?.DadosCitados ?? [])
            .Concat(Obrigatoriedade.DadosCitados)
            .Concat(Restricoes.SelectMany(static r => r.DadosCitados))
            .Concat((Impedimento?.DadosCitados ?? []).Where(f => !string.Equals(f, DadoCodigo, StringComparison.Ordinal)))
            .Distinct(StringComparer.Ordinal)];
}

