namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// Grava o formulário enviado, os documentos que passam a pertencer a ele, o histórico do que mudou e o comprovante, sem confirmar a transação. Quem
/// chama já avançou a revisão da inscrição, e por isso o número do comprovante não se repete.
/// </summary>
public sealed class RegistroDoEnvioDaConvocacao(
    IPreenchimentoDaConvocacaoRepository preenchimentos, IVinculoDosDocumentosNoEnvio vinculo,
    IHistoricoDosDocumentosNoEnvio historicoDosDocumentos, IComprovanteDaInscricaoRepository comprovantes)
{
    internal async Task<Result<EnvioRegistrado>> RegistrarAsync(EnvioConferidoDaConvocacao envio, CancellationToken cancellationToken)
    {
        PreenchimentoAbertoDaConvocacao aberto = envio.Entrada.Aberto;
        Result<ComprovanteInscricao> enviado = aberto.Preenchimento.Enviar(
            envio.Recebido(), aberto.Contexto.Admitidas, envio.Apuracao(), aberto.Momento);
        return enviado.IsFailure
            ? Result<EnvioRegistrado>.ValidationFailure(enviado.Errors)
            : Result<EnvioRegistrado>.Success(await GravarAsync(envio, enviado.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<EnvioRegistrado> GravarAsync(
        EnvioConferidoDaConvocacao envio, ComprovanteInscricao comprovante, CancellationToken cancellationToken)
    {
        PreenchimentoDaConvocacao preenchimento = envio.Entrada.Aberto.Preenchimento;
        int emitidos = await EmitidosAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        Guid preenchimentoId = await preenchimentos.GravarEnvioAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        await vinculo.VincularAsync(
            new DocumentosDoEnvio(preenchimento, preenchimentoId, envio.Correcoes,
                envio.Arquivos.Verificados().Select(static a => a.ArquivoId).ToHashSet(), envio.Entrada.Aberto.Contexto.Configuracao),
            cancellationToken).ConfigureAwait(false);
        await historicoDosDocumentos.RegistrarAsync(preenchimento.Autoria, comprovante.Documentos, cancellationToken).ConfigureAwait(false);
        await comprovantes.AdicionarComprovanteAsync(comprovante, cancellationToken).ConfigureAwait(false);
        RevisaoDoPreenchimentoDaConvocacao lida = envio.Entrada.Aberto.Pedido.Revisao;
        return new(lida with { Revisao = lida.Revisao + 1 }, comprovante.NumeroInscricao, emitidos + 1, comprovante.Instante);
    }

    private async Task<int> EmitidosAsync(PreenchimentoDaConvocacao preenchimento, CancellationToken cancellationToken) =>
        (await comprovantes.ContarComprovantesDasConvocacoesAsync(preenchimento.InscricaoId, cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(c => c.ConvocacaoId == preenchimento.Convocacao.Id && c.FormularioCodigo == preenchimento.FormularioCodigo)?.Quantos ?? 0;
}

/// <summary>O envio aceito de um formulário de convocação.</summary>
/// <param name="Revisao">O estado em que o envio deixou o formulário: a convocação, o código dele e o ETag seguinte.</param>
/// <param name="NumeroInscricao">O número da inscrição.</param>
/// <param name="NumeroDoComprovante">A posição do comprovante entre os do formulário nesta convocação.</param>
/// <param name="Instante">O instante do envio.</param>
public sealed record EnvioRegistrado(
    RevisaoDoPreenchimentoDaConvocacao Revisao, string NumeroInscricao, int NumeroDoComprovante, DateTimeOffset Instante);
