namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Encaminha o recurso ou registra a banca indicada pela unidade.</summary>
public sealed class EncaminhamentoPelaUnidade(
    IProcessoSeletivoRepository processos, IJulgamentosDeRecurso julgamentos,
    AcessoAoEncaminhamentoDoRecurso acesso, BancasDoRecursoSobTrava bancas,
    GravacaoDoJulgamento gravacao, TimeProvider relogio)
{
    public Task<Result> EncaminharAsync(IVerificadorDeAcesso verificador, JulgamentoSobAcesso alvo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(alvo);
        return ExecutarAsync(verificador, alvo, null, null, cancellationToken);
    }

    public Task<Result> IndicarAsync(IVerificadorDeAcesso verificador, JulgamentoSobAcesso alvo, Guid bancaId,
        PessoaDaBanca indicadoPor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(alvo);
        ArgumentNullException.ThrowIfNull(indicadoPor);
        return ExecutarAsync(verificador, alvo, bancaId, indicadoPor, cancellationToken);
    }

    private async Task<Result> ExecutarAsync(IVerificadorDeAcesso verificador, JulgamentoSobAcesso alvo,
        Guid? indicada, PessoaDaBanca? indicadoPor, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(alvo.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        AcessoAoJulgamentoSemBanca decisao = await acesso.DecidirAsync(verificador, (alvo.ProcessoSeletivoId, alvo.JulgamentoId), cancellationToken).ConfigureAwait(false);
        if (decisao.Resultado != ResultadoDoAcesso.Permitido)
            return Result.Failure(decisao.Resultado == ResultadoDoAcesso.Impedido ? AcessoAoProcesso.ImpedidoPorInscricao : AcessoAoProcesso.NaoEncontrado());
        Result<JulgamentoDeRecurso> primeiro = await LerAsync(alvo, cancellationToken).ConfigureAwait(false);
        if (primeiro.IsFailure) { return Result.Failure(primeiro.Error!); }
        BancasReunidas reunidas = await bancas.ReunirAsync(primeiro.Value!, indicada, cancellationToken).ConfigureAwait(false);
        // Outro encaminhamento pode ter sido gravado enquanto se aguardavam as bancas.
        Result<JulgamentoDeRecurso> relido = await LerAsync(alvo, cancellationToken).ConfigureAwait(false);
        if (relido.IsFailure) { return Result.Failure(relido.Error!); }
        Result<DestinoDoRecurso> destino = await bancas.ConferirAsync(relido.Value!, reunidas, indicada, cancellationToken).ConfigureAwait(false);
        if (destino.IsFailure) { return Result.ValidationFailure(destino.Errors); }
        return await GravarAsync(relido.Value!, destino.Value!, indicadoPor, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<JulgamentoDeRecurso>> LerAsync(JulgamentoSobAcesso alvo, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso? julgamento = await julgamentos.ObterParaEncaminharAsync(alvo.ProcessoSeletivoId, alvo.JulgamentoId, cancellationToken).ConfigureAwait(false);
        if (julgamento is null) { return Result<JulgamentoDeRecurso>.Failure(AcessoAoProcesso.NaoEncontrado()); }
        return julgamento.EncaminhamentoAtual is not null || julgamento.Decisao is not null
            ? Result<JulgamentoDeRecurso>.Failure(JulgamentoDeRecursoErrors.JaEncaminhado())
            : Result<JulgamentoDeRecurso>.Success(julgamento);
    }

    private async Task<Result> GravarAsync(JulgamentoDeRecurso julgamento, DestinoDoRecurso destino,
        PessoaDaBanca? indicadoPor, CancellationToken cancellationToken)
    {
        Result<EncaminhamentoDoRecurso> resultado = julgamento.Encaminhar(destino.BancaId, destino.VersaoRegenteId, relogio.GetUtcNow(), indicadoPor);
        if (resultado.IsFailure)
            throw new InvalidOperationException($"O julgamento {julgamento.Id} não pôde ser encaminhado ({resultado.Error?.Code}).");
        return await gravacao.GravarEncaminhamentoAsync(julgamento, cancellationToken).ConfigureAwait(false);
    }
}
