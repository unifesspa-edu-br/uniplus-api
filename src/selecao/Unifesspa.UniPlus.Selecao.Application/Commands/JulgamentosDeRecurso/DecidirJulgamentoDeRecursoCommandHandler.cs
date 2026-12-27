namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class DecidirJulgamentoDeRecursoCommandHandler
{
    public static async Task<(Result<ReciboDaDecisaoDoRecursoDto> Resposta, IEnumerable<object> Eventos)> Handle(DecidirJulgamentoDeRecursoCommand command,
        JulgamentoSobTrava sobTrava, MontagemDaAtuacaoNoJulgamento montagem, ICifradorDeTextoSensivel cifrador,
        GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(cifrador);
        ArgumentNullException.ThrowIfNull(gravacao);
        Result<AtoNoJulgamento> obtido = await sobTrava.ObterParaConduzirAsync(command.Alvo, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return (Result<ReciboDaDecisaoDoRecursoDto>.Failure(obtido.Error ?? throw new InvalidOperationException()), []); }
        return await ConferirAsync(command.Pedido, ato, montagem, cifrador, gravacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<ReciboDaDecisaoDoRecursoDto> Resposta, IEnumerable<object> Eventos)> ConferirAsync(PedidoDeDecisao pedido, AtoNoJulgamento ato,
        MontagemDaAtuacaoNoJulgamento montagem, ICifradorDeTextoSensivel cifrador,
        GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        Result<MotivosDaDecisao> lidos = await montagem
            .ListarMotivosAsync(ato.Julgamento, ato.NumeroDaVersaoRegente, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) { return (Result<ReciboDaDecisaoDoRecursoDto>.Failure(lidos.Error ?? throw new InvalidOperationException()), []); }
        MotivosDaDecisao motivos = lidos.Value ?? throw new InvalidOperationException();
        IReadOnlyList<FieldError> recusas = ato.Julgamento.ConferirDecisao(ato.Atuacao, pedido, motivos);
        return recusas.Count > 0
            ? (Result<ReciboDaDecisaoDoRecursoDto>.ValidationFailure(recusas), [])
            : await DecidirAsync(pedido, ato, motivos, cifrador, gravacao, cancellationToken).ConfigureAwait(false);
    }

    // Só o pedido sem recusa chega aqui: nada se cifra para um pedido que não se grava.
    private static async Task<(Result<ReciboDaDecisaoDoRecursoDto> Resposta, IEnumerable<object> Eventos)> DecidirAsync(PedidoDeDecisao pedido, AtoNoJulgamento ato,
        MotivosDaDecisao motivos, ICifradorDeTextoSensivel cifrador, GravacaoDoJulgamento gravacao,
        CancellationToken cancellationToken)
    {
        TextoSensivelCifrado cifrada = await cifrador
            .CifrarAsync(JustificativaDoJulgamento.Texto(pedido.Justificativa ?? throw new InvalidOperationException()), cancellationToken).ConfigureAwait(false);
        Result<DecisaoDeRecurso> decisao = ato.Julgamento.Decidir(ato.Atuacao, pedido, motivos, cifrada);
        if (decisao.IsFailure) { return (Result<ReciboDaDecisaoDoRecursoDto>.ValidationFailure(decisao.Errors), []); }

        DecisaoDeRecurso decidida = decisao.Value ?? throw new InvalidOperationException();
        Result gravado = await gravacao.GravarAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? (Result<ReciboDaDecisaoDoRecursoDto>.Success(new(decidida.Id)), Eventos(ato.Julgamento, decidida))
            : (Result<ReciboDaDecisaoDoRecursoDto>.Failure(gravado.Error ?? throw new InvalidOperationException()), []);
    }

    private static IEnumerable<object> Eventos(JulgamentoDeRecurso julgamento, DecisaoDeRecurso decisao) =>
        julgamento.PropostaAtual is { Notas.Count: > 0 } proposta && proposta.Id == decisao.PropostaId
            ? [new DecisaoDeRecursoSobreNotaEvent(julgamento.ProcessoSeletivoId, julgamento.Id, decisao.Id, decisao.DecididaEm)]
            : [];
}
