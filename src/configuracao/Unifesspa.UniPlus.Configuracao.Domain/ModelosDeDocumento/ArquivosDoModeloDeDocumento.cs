namespace Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

internal static class ArquivosDoModeloDeDocumento
{
    internal static bool FormatoOcupado(IEnumerable<ArquivoDoModeloDeDocumento> arquivos, FormatoDoArquivoDoModelo formato) =>
        arquivos.Any(a => a.Formato == formato && a.Situacao is SituacaoDoArquivoDoModelo.Confirmado or SituacaoDoArquivoDoModelo.EmVerificacao);
}
