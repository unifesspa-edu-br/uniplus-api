namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Os documentos de um cadastro que cabe à banca decidir, na ordem do comprovante de envio.</summary>
public sealed record ItensDaAnalise
{
    private ItensDaAnalise(IReadOnlyList<ItemDaAnalise> aDecidir) => ADecidir = aDecidir;

    public IReadOnlyList<ItemDaAnalise> ADecidir { get; }

    /// <summary>
    /// Os itens da etapa da banca. A exigência sem etapa, a de outra etapa e a facultativa sem arquivo ficam fora: não têm item nem
    /// identificador.
    /// </summary>
    public static ItensDaAnalise DaEtapa(Guid etapaDaBancaId, Guid avaliacaoId, IReadOnlyList<ExigenciaDoCadastro> exigencias)
    {
        ArgumentNullException.ThrowIfNull(exigencias);

        return new([.. exigencias
            .Where(exigencia => exigencia.EtapaId == etapaDaBancaId && exigencia.PrecisaDeDecisao)
            .Select(exigencia => new ItemDaAnalise(
                ItemDaAnalise.IdentificadorDe(avaliacaoId, exigencia.ExigenciaId, exigencia.OcorrenciaId),
                exigencia.ExigenciaId,
                exigencia.OcorrenciaId,
                exigencia.TemArquivo))]);
    }
}
