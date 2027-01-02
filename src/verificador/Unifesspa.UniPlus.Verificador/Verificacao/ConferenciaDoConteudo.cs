namespace Unifesspa.UniPlus.Verificador.Verificacao;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Observabilidade;

/// <summary>Confere o conteúdo de um arquivo já lido do envio: formato, senha de abertura, original esperado e antivírus.</summary>
internal sealed partial class ConferenciaDoConteudo(
    IConferenciaDaSenhaDoPdf senha, IClamd clamd, MetricasDoVerificador metricas, ILogger logger)
{
    /// <returns>Por que recusar; nulo quando o conteúdo passa em todas as conferências.</returns>
    public async Task<MotivoDaRecusa?> MotivoDeRecusaAsync(PedidoDeVerificacaoDeArquivo pedido, FileStream conteudo, CancellationToken cancellationToken)
    {
        MotivoDaRecusa? motivo = await MotivoDeRecusaDoFormatoAsync(pedido, conteudo, cancellationToken).ConfigureAwait(false)
            ?? await ComparacaoComOOriginal.MotivoDeRecusaAsync(conteudo, pedido.InicioEsperado, cancellationToken).ConfigureAwait(false);
        if (motivo is not null)
        {
            return motivo;
        }

        return await PassouNoAntivirusAsync(pedido, conteudo, cancellationToken).ConfigureAwait(false)
            ? null
            : MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca;
    }

    private async Task<MotivoDaRecusa?> MotivoDeRecusaDoFormatoAsync(PedidoDeVerificacaoDeArquivo pedido, FileStream conteudo, CancellationToken cancellationToken)
    {
        if (!await FormatoCorrespondeAsync(pedido, conteudo, cancellationToken).ConfigureAwait(false))
        {
            return MotivoDaRecusa.FormatoNaoCorresponde;
        }

        return await ExigeSenhaParaAbrirAsync(pedido, conteudo, cancellationToken).ConfigureAwait(false) ? MotivoDaRecusa.PdfComSenha : null;
    }

    private static async Task<bool> FormatoCorrespondeAsync(PedidoDeVerificacaoDeArquivo pedido, FileStream conteudo, CancellationToken cancellationToken)
    {
        conteudo.Position = 0;
        byte[] inicio = new byte[ConferenciaDoArquivo.BytesDeAssinatura];
        int lidos = await conteudo.ReadAtLeastAsync(inicio, inicio.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        return ConferenciaDoArquivo.FormatoCorresponde(pedido.FormatoDeclarado, inicio.AsSpan(0, lidos));
    }

    private async Task<bool> ExigeSenhaParaAbrirAsync(PedidoDeVerificacaoDeArquivo pedido, FileStream conteudo, CancellationToken cancellationToken)
    {
        if (pedido.FormatoDeclarado != FormatoDoArquivo.Pdf)
        {
            return false;
        }

        RespostaSobreASenha resposta = await senha.ConferirAsync(conteudo, cancellationToken).ConfigureAwait(false);
        if (resposta == RespostaSobreASenha.NaoConcluida)
        {
            metricas.RegistrarErro(OrigemDoErro.Pdf);
            LogLeituraDoPdfNaoConcluida(logger, pedido.ArquivoId);
        }

        return resposta == RespostaSobreASenha.PedeSenha;
    }

    private async Task<bool> PassouNoAntivirusAsync(PedidoDeVerificacaoDeArquivo pedido, FileStream conteudo, CancellationToken cancellationToken)
    {
        conteudo.Position = 0;
        ResultadoDoClamd analise = await clamd.VerificarAsync(conteudo, cancellationToken).ConfigureAwait(false);
        if (analise.Infectado)
        {
            LogAmeaca(logger, pedido.ArquivoId, analise.Assinatura);
        }

        return !analise.Infectado;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Arquivo {ArquivoId}: a leitura do PDF não terminou, e a senha não foi conferida; o antivírus decide")]
    private static partial void LogLeituraDoPdfNaoConcluida(ILogger logger, Guid arquivoId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Arquivo {ArquivoId} recusado pelo antivírus: assinatura {Assinatura}")]
    private static partial void LogAmeaca(ILogger logger, Guid arquivoId, string? assinatura);
}
