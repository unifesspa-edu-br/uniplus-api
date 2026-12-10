namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// Os eixos que a versão publicada congela no item que coleta um dado: como o campo é desenhado,
/// de onde vêm as opções, o formato do texto e a proteção do dado.
/// </summary>
public sealed record EixosDoItemCongelado(
    string TipoDeCampo,
    string OrigemValores,
    string? Formato,
    string ClassificacaoProtecao,
    string HipoteseLegal,
    string FinalidadeTratamento)
{
    public static EixosDoItemCongelado De(DadoColetado item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new(item.TipoDeCampo.Codigo(), item.OrigemValores.Codigo(), item.Formato, item.ClassificacaoProtecao, item.HipoteseLegal, item.FinalidadeTratamento);
    }

    /// <summary>As diferenças na ordem dos eixos e, em cada eixo, das versões publicadas.</summary>
    public static IReadOnlyList<TrocaDeEixo> Trocas(string dado, IEnumerable<EixosDoItemCongelado> publicados, EixosDoItemCongelado novo)
    {
        ArgumentException.ThrowIfNullOrEmpty(dado);
        ArgumentNullException.ThrowIfNull(publicados);
        ArgumentNullException.ThrowIfNull(novo);

        return TrocaDeEixo.Todas(dado, publicados.Select(static publicado => publicado.Eixos()), novo.Eixos());
    }

    internal IEnumerable<(string Eixo, string? Valor)> Eixos() =>
    [
        ("tipo de campo", TipoDeCampo),
        ("origem dos valores", OrigemValores),
        ("formato", Formato),
        ("classificação de proteção", ClassificacaoProtecao),
        ("hipótese legal", HipoteseLegal),
        ("finalidade do tratamento", FinalidadeTratamento),
    ];
}

/// <summary>
/// Os eixos que a versão publicada congela do dado citado em gatilho de documento ou não coletado: o
/// domínio, a cardinalidade e o ponto de resolução.
/// </summary>
public sealed record EixosDoMetadadoCongelado(TipoDoDado Dominio, QuantidadeDeValores Cardinalidade, string PontoResolucao)
{
    internal IEnumerable<(string Eixo, string? Valor)> Eixos() =>
    [
        ("domínio", Dominio.Codigo()),
        ("cardinalidade", Cardinalidade.Codigo()),
        ("ponto de resolução", PontoResolucao),
    ];
}

/// <summary>O que uma versão publicada congelou além dos itens: o metadado dos dados citados e a operação de cada agregado.</summary>
/// <param name="Metadados">Por código do dado citado em gatilho de documento ou não coletado.</param>
/// <param name="OperacaoDosAgregados">Por código do agregado, o token da operação.</param>
public sealed record EixosDeVersaoPublicada(
    IReadOnlyDictionary<string, EixosDoMetadadoCongelado> Metadados,
    IReadOnlyDictionary<string, string> OperacaoDosAgregados);

/// <summary>
/// Um eixo que a retificação congelaria diferente do que a versão publicada congelou, num
/// dado que o candidato já pode ter respondido (UNI-REQ-0144), ou na operação de um agregado de
/// grupo, que o dado de membro já coletado alimenta.
/// </summary>
public sealed record TrocaDeEixo(string Dado, string Eixo, string? Publicado, bool DeAgregado = false)
{
    public const string Codigo = RetificacaoErrorCodes.EixoDoDadoJaColetadoAlterado;

    public DomainError ParaErro() => new(Codigo, DeAgregado ? MensagemDoAgregado() : MensagemDoDado());

    private string MensagemDoDado() =>
        $"O dado '{Dado}' já foi coletado por versão publicada do edital e o eixo '{Eixo}' dele mudou em relação ao valor publicado '{Publicado ?? "(vazio)"}'. "
        + "O dado já coletado mantém a definição da versão publicada: a retificação não a troca, e a mudança vale para processo novo.";

    private string MensagemDoAgregado() =>
        $"O resumo de grupo '{Dado}' já foi usado por versão publicada do edital e a operação dele mudou em relação ao valor publicado '{Publicado ?? "(vazio)"}'. "
        + "O resumo de grupo já usado mantém a definição da versão publicada: a retificação não a troca, e a mudança vale para processo novo.";

    internal static IReadOnlyList<TrocaDeEixo> Todas(
        string dado, IEnumerable<IEnumerable<(string Eixo, string? Valor)>> publicados, IEnumerable<(string Eixo, string? Valor)> novo) =>
        [.. publicados.SelectMany(publicado => publicado.Zip(novo).Select((par, indice) => (par, indice)))
            .Where(static item => !string.Equals(item.par.First.Valor, item.par.Second.Valor, StringComparison.Ordinal))
            .OrderBy(static item => item.indice)
            .Select(item => new TrocaDeEixo(dado, item.par.First.Eixo, item.par.First.Valor))
            .Distinct()];
}
