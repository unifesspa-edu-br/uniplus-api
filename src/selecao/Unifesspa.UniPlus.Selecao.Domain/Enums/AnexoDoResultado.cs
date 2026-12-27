namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>O anexo do resultado a que um arquivo gerado pertence.</summary>
public enum AnexoDoResultado
{
    [CodigoDeContrato("CLASSIFICACAO", TextosDosAnexosDoResultado.TituloDaClassificacao)]
    Classificacao = 1,

    [CodigoDeContrato("LISTA_DE_ESPERA", TextosDosAnexosDoResultado.TituloDaListaDeEspera)]
    ListaDeEspera = 2,

    [CodigoDeContrato("RESULTADO_DA_HABILITACAO", TextosDosAnexosDoResultado.TituloDaHabilitacao)]
    ResultadoDaHabilitacao = 3,
}
