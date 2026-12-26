namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class MotivosDeRecusaDoArquivo
{
    public static MotivoDeRecusaDoArquivo? DoContrato(MotivoDaRecusa motivo) => motivo switch
    {
        MotivoDaRecusa.TamanhoExcedido => MotivoDeRecusaDoArquivo.TamanhoExcedido,
        MotivoDaRecusa.FormatoNaoCorresponde => MotivoDeRecusaDoArquivo.FormatoNaoCorresponde,
        MotivoDaRecusa.PdfComSenha => MotivoDeRecusaDoArquivo.PdfComSenha,
        MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca => MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca,
        MotivoDaRecusa.OriginalNaoCorresponde => MotivoDeRecusaDoArquivo.NaoEOArquivoGerado,
        MotivoDaRecusa.OriginalSemAcrescimo => MotivoDeRecusaDoArquivo.SemAssinatura,
        _ => null,
    };
}
