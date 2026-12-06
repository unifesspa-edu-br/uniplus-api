namespace Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Os dados de que uma regra do formulário pode depender (UNI-REQ-0145): as respostas a campos
/// anteriores na ordem do formulário, os dados já conhecidos antes dele — os de outro formulário, os
/// coletados pela inscrição (UNI-REQ-0144) — e os dados derivados por regra cujas dependências
/// estão todas entre esses.
/// </summary>
public sealed class DependenciasDoFormulario
{
    /// <summary>A posição de um termo: depois de todos os campos do formulário, qualquer que seja a ordem deles.</summary>
    public const long PosicaoDosTermos = long.MaxValue;

    private const long ConhecidoAntes = -1;

    private readonly IReadOnlyDictionary<string, int> _posicoes;
    private readonly IReadOnlySet<string> _conhecidosAntes;
    private readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> _derivacoes;
    private readonly IReadOnlySet<string> _camposDeMembros;
    private readonly Dictionary<string, long?> _conhecidoEm = new(StringComparer.Ordinal);

    private DependenciasDoFormulario(
        IReadOnlyDictionary<string, int> posicoes,
        IReadOnlySet<string> conhecidosAntes,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes,
        IReadOnlySet<string> camposDeMembros)
    {
        _posicoes = posicoes;
        _conhecidosAntes = conhecidosAntes;
        _derivacoes = derivacoes;
        _camposDeMembros = camposDeMembros;
    }

    /// <param name="posicoes">A posição de cada campo do formulário, na ordem de coleta.</param>
    /// <param name="conhecidosAntes">Os dados conhecidos antes do primeiro campo do formulário.</param>
    /// <param name="derivacoes">As dependências de cada dado derivado por regra.</param>
    public static DependenciasDoFormulario Criar(
        IReadOnlyDictionary<string, int> posicoes,
        IReadOnlySet<string> conhecidosAntes,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        Criar(posicoes, conhecidosAntes, derivacoes, new HashSet<string>(StringComparer.Ordinal));

    internal static DependenciasDoFormulario Criar(
        IReadOnlyDictionary<string, int> posicoes, IReadOnlySet<string> conhecidosAntes,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes, IReadOnlySet<string> camposDeMembros)
    {
        ArgumentNullException.ThrowIfNull(posicoes);
        ArgumentNullException.ThrowIfNull(conhecidosAntes);
        ArgumentNullException.ThrowIfNull(derivacoes);
        return new DependenciasDoFormulario(posicoes, conhecidosAntes, derivacoes, camposDeMembros);
    }

    /// <summary>Se uma regra na posição dada pode citar o dado, e por que não, quando não pode.</summary>
    public RecusaDeCitacao? Conferir(string citado, long posicaoDoCitante)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(citado);
        if (_camposDeMembros.Contains(citado) && !_conhecidosAntes.Contains(citado))
        {
            return RecusaDeCitacao.DadoNaoConhecido;
        }

        return ConhecidoEm(citado, []) switch
        {
            null => RecusaDeCitacao.DadoNaoConhecido,
            { } posicao when posicao >= posicaoDoCitante => RecusaDeCitacao.DadoPosterior,
            _ => null,
        };
    }

    /// <summary>
    /// A posição a partir da qual o dado é conhecido: a do próprio campo, antes do formulário para o
    /// pressuposto, e a da última dependência para o derivado. Nula quando o dado não é conhecido no
    /// formulário, inclusive o derivado que depende, direta ou indiretamente, de si mesmo.
    /// </summary>
    private long? ConhecidoEm(string dado, HashSet<string> emAvaliacao)
    {
        if (_conhecidoEm.TryGetValue(dado, out long? calculado))
        {
            return calculado;
        }

        if (!TentarPosicionar(dado, emAvaliacao, out long? posicao))
        {
            return null;
        }

        _conhecidoEm[dado] = posicao;
        return posicao;
    }

    private bool TentarPosicionar(string dado, HashSet<string> emAvaliacao, out long? posicao)
    {
        posicao = PosicaoDoCampoOuDoPressuposto(dado);
        if (posicao is not null)
        {
            return true;
        }

        if (!_derivacoes.TryGetValue(dado, out IReadOnlyCollection<string>? dependencias) || !emAvaliacao.Add(dado))
        {
            return false;
        }

        posicao = PosicaoDoDerivado(dependencias, emAvaliacao);
        emAvaliacao.Remove(dado);
        return true;
    }

    private long? PosicaoDoCampoOuDoPressuposto(string dado) =>
        _conhecidosAntes.Contains(dado) ? ConhecidoAntes
        : _posicoes.TryGetValue(dado, out int doCampo) ? doCampo
        : null;

    private long? PosicaoDoDerivado(IReadOnlyCollection<string> dependencias, HashSet<string> emAvaliacao)
    {
        long posicao = ConhecidoAntes;
        foreach (string dependencia in dependencias)
        {
            if (ConhecidoEm(dependencia, emAvaliacao) is not { } daDependencia)
            {
                return null;
            }

            posicao = Math.Max(posicao, daDependencia);
        }

        return posicao;
    }
}

/// <summary>Por que uma regra do formulário não pode citar um dado.</summary>
public enum RecusaDeCitacao
{
    /// <summary>O dado não é campo do formulário, nem conhecido antes dele, nem derivado desses.</summary>
    DadoNaoConhecido = 1,

    /// <summary>O dado só fica conhecido no próprio campo ou depois dele.</summary>
    DadoPosterior = 2,
}
