namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ArquivosAssinadosDoResultado
{
    internal static DocumentoAPublicar? UltimoConfirmado(ArquivoDoResultado pdf, IReadOnlyList<DocumentoAPublicar> assinados) =>
        assinados.Where(assinado => assinado.ArquivoGeradoId == pdf.DocumentoAPublicarId && assinado.Situacao == StatusArquivoEnviado.Confirmado)
            .OrderByDescending(static assinado => assinado.ConfirmadoEm).ThenByDescending(static assinado => assinado.Id).FirstOrDefault();

    internal static DomainError? RecusaPorFaltas(DocumentoDoResultado documento, Func<ArquivoDoResultado, bool> presente)
    {
        ArquivoDoResultado[] partes = [.. documento.Arquivos.Where(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf)];
        int faltam = partes.Count(arquivo => !presente(arquivo));
        return faltam == 0 ? null : new(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado,
            $"Faltam os arquivos assinados de {faltam} das {partes.Length} partes das listas.");
    }
}
