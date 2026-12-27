namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using System.Data.Common;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Gera os arquivos de um documento do resultado já pedido e termina a geração. Nenhuma transação nem trava fica aberta enquanto os
/// arquivos são montados, convertidos e gravados.
/// </summary>
public sealed partial class GeracaoDoDocumentoDoResultado(
    IDocumentosDoResultadoRepository documentos, ConferenciaDosDadosDoDocumento dados, MontagemDosArquivosDoDocumento montagem,
    GravacaoDosArquivosDoDocumento gravados, FimDaGeracaoDoDocumento fim, TimeProvider relogio, ILogger<GeracaoDoDocumentoDoResultado> logger)
{
    /// <summary>
    /// Pode ser repetida: o documento que não existe ou já terminou não muda. O cancelamento de quem chama e a falha passageira do
    /// banco saem como exceção e deixam o documento em geração, para uma nova tentativa; qualquer outra falha fica gravada nele.
    /// </summary>
    public async Task GerarAsync(Guid documentoId, CancellationToken cancellationToken)
    {
        if (await documentos.ObterAsync(documentoId, cancellationToken).ConfigureAwait(false) is not { Situacao: SituacaoDoDocumentoDoResultado.EmGeracao } documento)
            return;
        using CancellationTokenSource prazo = new(TempoRestante(documento), relogio);
        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, prazo.Token);
        try
        {
            await GerarNoPrazoAsync(documento, limite.Token).ConfigureAwait(false);
        }
        catch (Exception causa) when (!cancellationToken.IsCancellationRequested && !EhPassageiraDoBanco(causa))
        {
            await RegistrarFalhaAsync(documentoId, prazo.IsCancellationRequested ? FalhaNaGeracaoDoDocumento.TempoEsgotado : Falha(causa), causa, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task GerarNoPrazoAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await dados.LerAsync(documento, cancellationToken).ConfigureAwait(false) is not { } lidos)
        {
            await fim.DescartarAsync(documento.Id, cancellationToken).ConfigureAwait(false);
            return;
        }

        IReadOnlyList<ArquivoAConverter> montados = await montagem.MontarAsync(documento, lidos, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ArquivoGerado> gerados = await GravarAsync(documento, montados, cancellationToken).ConfigureAwait(false);
        await fim.ConcluirAsync(documento, gerados, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<ArquivoGerado>> GravarAsync(
        DocumentoDoResultado documento, IReadOnlyList<ArquivoAConverter> montados, CancellationToken cancellationToken)
    {
        List<ArquivoGerado> gerados = [];
        foreach (ArquivoAConverter arquivo in montados)
        {
            cancellationToken.ThrowIfCancellationRequested();
            gerados.Add(await gravados.GravarAsync(documento, arquivo, cancellationToken).ConfigureAwait(false));
        }

        return gerados;
    }

    private Task RegistrarFalhaAsync(Guid documentoId, FalhaNaGeracaoDoDocumento falha, Exception causa, CancellationToken cancellationToken)
    {
        Registrar(documentoId, falha, causa);
        return fim.FalharAsync(documentoId, falha, cancellationToken);
    }

    private void Registrar(Guid documentoId, FalhaNaGeracaoDoDocumento falha, Exception causa)
    {
        if (causa is FalhaAoGuardarArquivoGeradoException { InnerException: { } recusa })
            LogArquivoNaoGuardado(logger, documentoId, CaminhoDosAnexosDoResultado.Prefixo, recusa.GetType().Name, recusa.StackTrace);
        else
            LogFalha(logger, documentoId, falha.Codigo(), (causa as FalhaNaGeracaoDoPdfException)?.Motivo, causa.GetType().Name, causa.StackTrace);
    }

    private TimeSpan TempoRestante(DocumentoDoResultado documento)
    {
        TimeSpan restante = documento.PrazoAte - relogio.GetUtcNow();
        return restante > TimeSpan.Zero ? restante : TimeSpan.Zero;
    }

    private static FalhaNaGeracaoDoDocumento Falha(Exception causa) => causa switch
    {
        FalhaAoGuardarArquivoGeradoException => FalhaNaGeracaoDoDocumento.ServicoIndisponivel,
        FalhaNaGeracaoDoPdfException
        {
            Motivo: MotivoDaFalhaNaGeracaoDoPdf.Indisponivel or MotivoDaFalhaNaGeracaoDoPdf.NaoConfigurado,
        } => FalhaNaGeracaoDoDocumento.ServicoIndisponivel,
        FalhaNaGeracaoDoPdfException { Motivo: MotivoDaFalhaNaGeracaoDoPdf.TempoEsgotado } => FalhaNaGeracaoDoDocumento.TempoEsgotado,
        _ => FalhaNaGeracaoDoDocumento.ArquivoNaoGerado,
    };

    // A exceção do banco pode vir dentro de outra. O comando interrompido pelo cancelamento também a traz, e é um cancelamento.
    private static bool EhPassageiraDoBanco(Exception causa) =>
        causa is not OperationCanceledException
        && (causa is DbException { IsTransient: true } || OptimisticConcurrencyViolation.Is(causa)
            || (causa.InnerException is { } interna && EhPassageiraDoBanco(interna)));

    // A mensagem da exceção fica fora do registro, porque pode trazer nome, número ou nota de uma pessoa.
    [LoggerMessage(Level = LogLevel.Error,
        Message = "A geração do documento do resultado {DocumentoId} falhou: {Falha}. Motivo do serviço de PDF: {MotivoDoPdf}. Exceção {TipoDaExcecao} em {Pilha}")]
    private static partial void LogFalha(
        ILogger logger, Guid documentoId, string falha, MotivoDaFalhaNaGeracaoDoPdf? motivoDoPdf, string tipoDaExcecao, string? pilha);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "A geração do documento do resultado {DocumentoId} falhou: o armazenamento não aceitou o arquivo. Confira se ele está disponível "
            + "e se a credencial da API pode gravar em {Caminho}. Exceção {TipoDaExcecao} em {Pilha}")]
    private static partial void LogArquivoNaoGuardado(ILogger logger, Guid documentoId, string caminho, string tipoDaExcecao, string? pilha);
}
