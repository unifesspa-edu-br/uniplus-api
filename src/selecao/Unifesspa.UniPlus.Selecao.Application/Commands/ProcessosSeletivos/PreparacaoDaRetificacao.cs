namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ProcessosSeletivos.Retificacao;

using Services.DocumentoDaConfiguracao;
using Services.Retificacao;

internal static class PreparacaoDaRetificacao
{
    internal static RetificacaoPeloDocumento DoDocumento(ProcessoSeletivo processo, BaseDaRetificacao baseDaRetificacao,
        DocumentoLido documento, CiclosNovosDeclarados ciclos, ComparacaoComAVersaoBase comparacao)
    {
        AlteracoesDoDocumento alteracoes = comparacao.Comparar(baseDaRetificacao.VersaoVigente, documento.Documento);
        DeclaracoesDoDocumento declaracoes = DeclaracoesDoDocumentoLidas.De(documento.Documento);
        DocumentoDaRetificacao enviado = DocumentoDaRetificacao.DoProcesso(
            alteracoes, PeriodosRetificados.Das(declaracoes), processo, declaracoes, documento.Documento);
        return new RetificacaoPeloDocumento(baseDaRetificacao, enviado, ciclos);
    }
}
