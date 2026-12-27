namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A decisão conferida sobre um documento, com o texto na forma em que é gravado.</summary>
public sealed record DecisaoConferida(
    ItemDaAnalise Item, ResultadoDoItemDoParecer Resultado, Guid? MotivoId, string? Texto, IReadOnlyList<string> ItensDoEdital,
    DateOnly? DataDeEmissao, DateOnly? DataDeVencimento)
{
    public override string ToString() => nameof(DecisaoConferida);

    /// <summary>A decisão de um documento que já passou pelas conferências.</summary>
    internal static DecisaoConferida De(ItemDaAnalise item, DecisaoInformada decisao) =>
        new(item, decisao.ResultadoReconhecido!.Value, decisao.MotivoId, TextoDoParecer.DaExplicacaoOuNulo(decisao.Texto),
            ItensDoEditalDescumpridos.Criar(decisao.ItensDoEdital, nameof(decisao.ItensDoEdital)).Value!.Itens,
            decisao.DataDeEmissao, decisao.DataDeVencimento);

    /// <summary>O que se cifra sobre o documento decidido.</summary>
    /// <param name="registroId">O registro a que o conteúdo pertence.</param>
    /// <param name="sha256DosArquivos">O SHA-256 de cada arquivo analisado.</param>
    public ConteudoDoItemDoParecer Conteudo(Guid registroId, IReadOnlyCollection<string> sha256DosArquivos) =>
        new(registroId, Resultado, MotivoId, ItensDoEdital, Texto, ArquivosAnalisados.De(sha256DosArquivos))
        {
            DataDeEmissao = DataDeEmissao,
            DataDeVencimento = DataDeVencimento,
        };
}

/// <summary>A resposta conferida a um item da lista de conferência.</summary>
public sealed record MarcacaoConferida(string Chave, RespostaDaConferencia Resposta)
{
    public override string ToString() => nameof(MarcacaoConferida);
}

/// <summary>
/// O parecer que passou por todas as conferências. O resultado é calculado das decisões por documento e das exigências, e nunca informado por quem avalia.
/// </summary>
public sealed record ParecerConferido
{
    private ParecerConferido(ParecerInformado parecer, IReadOnlyList<ItemDaAnalise> itens, ResultadoDasExigencias resultado,
        IReadOnlyList<string> chavesDeConferencia)
    {
        Deferida = resultado is ResultadoDasExigencias.TodasAtendidas;
        MotivoFavoravelId = parecer.MotivoFavoravelId;
        TextoDoAceite = TextoDoParecer.DaExplicacaoOuNulo(parecer.TextoDoAceite);
        Itens = [.. itens.Select(item => DecisaoConferida.De(item, parecer.Itens.Single(decisao => decisao.ItemId == item.ItemId)))];
        Marcacoes = ConferenciaDasMarcacoes.Conferidas(parecer.Marcacoes, chavesDeConferencia);
    }

    public Guid? MotivoFavoravelId { get; }

    public string? TextoDoAceite { get; }

    /// <summary>As decisões, na ordem dos documentos do cadastro.</summary>
    public IReadOnlyList<DecisaoConferida> Itens { get; }

    /// <summary>As respostas, na ordem da lista de conferência da banca.</summary>
    public IReadOnlyList<MarcacaoConferida> Marcacoes { get; }

    /// <summary>
    /// Deferida quando todas as exigências que contam para o resultado são atendidas, mesmo com documento não aceito, e indeferida quando
    /// alguma não é. As marcações da lista de conferência não mudam o resultado.
    /// </summary>
    public bool Deferida { get; }

    /// <summary>Confere o parecer inteiro e reúne as recusas na ordem: documentos, aceite e lista de conferência.</summary>
    /// <param name="parecer">O parecer como foi enviado.</param>
    /// <param name="analise">Os documentos que cabe à banca decidir.</param>
    /// <param name="itensSemAcesso">Os itens cujo documento quem avalia não pode abrir.</param>
    /// <param name="motivos">Os motivos que o edital escolheu para a banca.</param>
    /// <param name="chavesDeConferencia">Os itens de conferência que valem para a pessoa candidata e que quem avalia pode ver.</param>
    /// <returns>
    /// Falha só com <c>AvaliacaoDaConvocacaoErrorCodes.SemItemADecidir</c> quando não há documento a decidir: sem item não existe
    /// parecer, e muito menos deferimento. Nos outros casos, todas as recusas do conteúdo juntas.
    /// </returns>
    public static Result<ParecerConferido> Conferir(
        ParecerInformado parecer,
        ItensDaAnalise analise,
        IReadOnlyCollection<Guid> itensSemAcesso,
        IReadOnlyCollection<MotivoDoParecer> motivos,
        IReadOnlyList<string> chavesDeConferencia)
    {
        ArgumentNullException.ThrowIfNull(parecer);
        ArgumentNullException.ThrowIfNull(analise);
        ArgumentNullException.ThrowIfNull(itensSemAcesso);
        ArgumentNullException.ThrowIfNull(motivos);
        ArgumentNullException.ThrowIfNull(chavesDeConferencia);
        return analise.ADecidir.Count == 0
            ? Result<ParecerConferido>.Failure(AvaliacaoDaConvocacaoErrors.SemItemADecidir())
            : ConferirConteudo(parecer, analise, itensSemAcesso, motivos, chavesDeConferencia);
    }

    public override string ToString() => nameof(ParecerConferido);

    private static Result<ParecerConferido> ConferirConteudo(
        ParecerInformado parecer,
        ItensDaAnalise analise,
        IReadOnlyCollection<Guid> itensSemAcesso,
        IReadOnlyCollection<MotivoDoParecer> motivos,
        IReadOnlyList<string> chavesDeConferencia)
    {
        ResultadoDasExigencias resultado = CalculoDoResultadoDasExigencias.Calcular(analise, parecer.Itens);
        IReadOnlyList<FieldError> recusas = RecusasDoConteudo(parecer, analise, resultado, itensSemAcesso, motivos, chavesDeConferencia);
        return recusas.Count > 0
            ? Result<ParecerConferido>.ValidationFailure(recusas)
            : Result<ParecerConferido>.Success(new(parecer, analise.ADecidir, resultado, chavesDeConferencia));
    }

    private static IReadOnlyList<FieldError> RecusasDoConteudo(
        ParecerInformado parecer,
        ItensDaAnalise analise,
        ResultadoDasExigencias resultado,
        IReadOnlyCollection<Guid> itensSemAcesso,
        IReadOnlyCollection<MotivoDoParecer> motivos,
        IReadOnlyList<string> chavesDeConferencia) =>
    [
        .. ConferenciaDosItensDoParecer.Conferir(parecer.Itens, analise.ADecidir, itensSemAcesso, motivos),
        .. ConferenciaDoAceiteSemDocumento.Conferir(parecer.Itens, analise),
        .. ConferenciaDoAceite.Conferir(parecer, resultado, motivos),
        .. ConferenciaDasMarcacoes.Conferir(parecer.Marcacoes, chavesDeConferencia),
    ];
}
