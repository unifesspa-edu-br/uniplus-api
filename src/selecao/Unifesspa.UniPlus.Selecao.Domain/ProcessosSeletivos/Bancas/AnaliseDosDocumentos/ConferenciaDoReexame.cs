namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As decisões do reexame passam pelas mesmas conferências por documento que as do parecer. Todo documento reexaminado tem arquivo, o
/// do recurso, ainda que nada tenha sido entregue antes: o aceite pede as datas que a exigência pede.
/// </summary>
public static class ConferenciaDoReexame
{
    /// <param name="decisoes">O que o pedido decide.</param>
    /// <param name="itens">Os documentos por concluir que a leitura atual do cadastro oferece para decidir.</param>
    /// <param name="itensSemAcesso">Os documentos que quem conclui não pode abrir.</param>
    /// <param name="foraDaLeitura">
    /// Os documentos por concluir que a leitura atual não oferece para decidir: estão sem acesso e recusam a conclusão como os demais.
    /// </param>
    /// <param name="motivos">Os motivos que a banca pode citar.</param>
    /// <returns>As decisões na ordem dos documentos, ou todas as recusas do conteúdo juntas.</returns>
    public static Result<IReadOnlyList<DecisaoConferida>> Conferir(
        IReadOnlyList<DecisaoInformada> decisoes, IReadOnlyList<ItemDaAnalise> itens, IReadOnlyCollection<Guid> itensSemAcesso,
        IReadOnlyCollection<Guid> foraDaLeitura, IReadOnlyCollection<MotivoDoParecer> motivos)
    {
        ArgumentNullException.ThrowIfNull(foraDaLeitura);
        ArgumentNullException.ThrowIfNull(decisoes);
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(itensSemAcesso);
        ArgumentNullException.ThrowIfNull(motivos);
        ItemDaAnalise[] comArquivo = [.. itens.Select(static item => item with { Apresentado = true })];
        FieldError[] recusas = Recusas(decisoes, comArquivo, itensSemAcesso, foraDaLeitura, motivos);

        return recusas.Length > 0
            ? Result<IReadOnlyList<DecisaoConferida>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<DecisaoConferida>>.Success(
                [.. comArquivo.Select(item => DecisaoConferida.De(item, decisoes.Single(decisao => decisao.ItemId == item.ItemId)))]);
    }

    private static FieldError[] Recusas(IReadOnlyList<DecisaoInformada> decisoes, IReadOnlyList<ItemDaAnalise> comArquivo,
        IReadOnlyCollection<Guid> itensSemAcesso, IReadOnlyCollection<Guid> foraDaLeitura, IReadOnlyCollection<MotivoDoParecer> motivos) =>
    [
        .. ConferenciaDosItensDoParecer.Conferir(decisoes, comArquivo, itensSemAcesso, motivos),
        .. ConferenciaDosItensDoParecer.SemAcesso(foraDaLeitura),
    ];
}
