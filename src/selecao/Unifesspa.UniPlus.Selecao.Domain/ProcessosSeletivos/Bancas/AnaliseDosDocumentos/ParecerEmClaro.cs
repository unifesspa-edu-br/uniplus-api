namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Tudo o que um parecer guarda cifrado, antes de cifrado ou depois de decifrado.</summary>
/// <param name="Conteudo">O resultado e o aceite, do parecer inteiro.</param>
/// <param name="Documentos">Uma decisão por documento.</param>
/// <param name="Marcacoes">As respostas da lista de conferência.</param>
public sealed record ParecerEmClaro(ConteudoDoParecer Conteudo, IReadOnlyList<DocumentoDecidido> Documentos, ConteudoDasMarcacoes Marcacoes)
{
    /// <summary>
    /// O parecer conferido com os identificadores dos registros que vão ser gravados, escolhidos aqui porque cada conteúdo cifrado
    /// leva o do seu.
    /// </summary>
    /// <param name="conferido">O parecer que passou por todas as conferências.</param>
    /// <param name="arquivos">Os arquivos de cada documento decidido.</param>
    /// <param name="escolhaDaListaId">A escolha da lista de conferência que quem avaliou leu; nula quando não leu uma escolha.</param>
    public static ParecerEmClaro De(ParecerConferido conferido, IReadOnlyCollection<ArquivosDoItem> arquivos, Guid? escolhaDaListaId)
    {
        ArgumentNullException.ThrowIfNull(conferido);
        ArgumentNullException.ThrowIfNull(arquivos);
        Guid parecerId = Guid.CreateVersion7();
        return new(
            new(parecerId, conferido.Deferida, conferido.MotivoFavoravelId, conferido.TextoDoAceite),
            [.. conferido.Itens.Select(decisao => Documento(decisao, arquivos.Single(item => item.ItemId == decisao.Item.ItemId)))],
            new(parecerId, escolhaDaListaId, conferido.Marcacoes));
    }

    /// <summary>Se os dois pareceres dizem o mesmo: resultado, aceite, cada documento e cada marcação, sobre a mesma escolha de lista.</summary>
    public bool TemOMesmoConteudoQue(ParecerEmClaro outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return Conteudo.DizOMesmoQue(outro.Conteudo)
            && Marcacoes.EscolhaDaListaId == outro.Marcacoes.EscolhaDaListaId
            && Marcacoes.Marcacoes.SequenceEqual(outro.Marcacoes.Marcacoes)
            && Documentos.Count == outro.Documentos.Count
            && Documentos.All(documento => outro.Documentos.Any(documento.DecideOMesmoQue));
    }

    public override string ToString() => nameof(ParecerEmClaro);

    private static DocumentoDecidido Documento(DecisaoConferida decisao, ArquivosDoItem arquivos) => new(
        decisao.Item.ItemId,
        arquivos.ComprovanteId,
        new(Guid.CreateVersion7(), decisao.Resultado, decisao.MotivoId, decisao.ItensDoEdital, decisao.Texto,
            ArquivosAnalisados.De(arquivos.Sha256DosArquivos))
        {
            DataDeEmissao = decisao.DataDeEmissao,
            DataDeVencimento = decisao.DataDeVencimento,
        });
}
