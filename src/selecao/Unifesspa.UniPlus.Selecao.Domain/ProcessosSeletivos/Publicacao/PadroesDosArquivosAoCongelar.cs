namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PadroesDosArquivosAoCongelar(
    IReadOnlyList<(RequisitosDoDocumento Requisitos, FormatosPermitidos Formatos, int? Tamanho)> Mudancas)
{
    internal static PadroesDosArquivosAoCongelar Planejar(
        IReadOnlyCollection<DocumentoExigido> exigencias, IReadOnlyDictionary<Guid, PadraoDeArquivoDoTipo> padroes)
    {
        List<(RequisitosDoDocumento, FormatosPermitidos, int?)> mudancas = [];
        foreach (DocumentoExigido exigencia in exigencias.Where(e => HerdaDoTipo(e) && padroes.ContainsKey(e.TipoDocumentoOrigemId)))
        {
            PadraoDeArquivoDoTipo padrao = padroes[exigencia.TipoDocumentoOrigemId];
            RequisitosDoDocumento requisitos = exigencia.Requisitos;
            mudancas.Add((requisitos, requisitos.FormatosAoCongelar(padrao), padrao.TamanhoMaximoParaExigencia));
        }

        return new(mudancas);
    }

    private static bool HerdaDoTipo(DocumentoExigido exigencia) =>
        exigencia.Requisitos.FormatosHerdados || exigencia.Requisitos.TamanhoHerdado;

    internal void Aplicar()
    {
        foreach ((RequisitosDoDocumento requisitos, FormatosPermitidos formatos, int? tamanho) in Mudancas)
        {
            requisitos.AplicarPadrao(formatos, tamanho);
        }
    }
}
