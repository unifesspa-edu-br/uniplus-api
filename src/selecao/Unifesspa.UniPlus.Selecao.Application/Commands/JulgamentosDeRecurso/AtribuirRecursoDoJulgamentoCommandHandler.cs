namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class AtribuirRecursoDoJulgamentoCommandHandler
{
    public static async Task<Result<ReciboDaAtribuicaoDoRecursoDto>> Handle(AtribuirRecursoDoJulgamentoCommand command,
        JulgamentoSobTrava sobTrava, ConferenciaDoDestino doDestino, ICifradorDeTextoSensivel cifrador, GravacaoDoJulgamento gravacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(doDestino);
        ArgumentNullException.ThrowIfNull(cifrador);
        ArgumentNullException.ThrowIfNull(gravacao);
        Result<AtoNoJulgamento> obtido = await sobTrava
            .ObterAsync(command.Alvo, PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false);
        return obtido.Value is { } ato
            ? await PelaFormaDaBancaAsync(command, ato, doDestino, cifrador, gravacao, cancellationToken).ConfigureAwait(false)
            : Result<ReciboDaAtribuicaoDoRecursoDto>.Failure(obtido.Error!);
    }

    // Na banca que vota não há o que atribuir, e nada do pedido se confere.
    private static Task<Result<ReciboDaAtribuicaoDoRecursoDto>> PelaFormaDaBancaAsync(AtribuirRecursoDoJulgamentoCommand command,
        AtoNoJulgamento ato, ConferenciaDoDestino doDestino, ICifradorDeTextoSensivel cifrador, GravacaoDoJulgamento gravacao,
        CancellationToken cancellationToken) => ato.Atuacao.UmaSoPessoaDecide
        ? ConferirEAtribuirAsync(command, ato, doDestino, cifrador, gravacao, cancellationToken)
        : Task.FromResult(Result<ReciboDaAtribuicaoDoRecursoDto>.ValidationFailure(
            ato.Julgamento.ConferirAtribuicao(ato.Atuacao, command.AtribuicaoVistaId, destino: null)));

    private static async Task<Result<ReciboDaAtribuicaoDoRecursoDto>> ConferirEAtribuirAsync(AtribuirRecursoDoJulgamentoCommand command,
        AtoNoJulgamento ato, ConferenciaDoDestino doDestino, ICifradorDeTextoSensivel cifrador, GravacaoDoJulgamento gravacao,
        CancellationToken cancellationToken)
    {
        DestinoConferido destino = await doDestino.ConferirAsync(command.Alvo.ProcessoSeletivoId, command.Alvo.BancaId,
            command.DesignacaoId, ato.Atuacao.NaVotacao.Instante, cancellationToken).ConfigureAwait(false);
        Result<TextoSensivel> justificativa = JustificativaDeQuemConduz.Conferir(command.Justificativa);
        List<FieldError> recusas = Recusas(command, ato, destino, justificativa);

        // Só o pedido sem recusa é cifrado; sem designação informada ele sempre tem uma.
        return recusas is [] && destino.Designacao is { } escolhida
            ? await AtribuirAsync(command, ato, escolhida,
                await cifrador.CifrarAsync(justificativa.Value!, cancellationToken).ConfigureAwait(false),
                gravacao, cancellationToken).ConfigureAwait(false)
            : Result<ReciboDaAtribuicaoDoRecursoDto>.ValidationFailure(recusas);
    }

    // As recusas saem juntas: as do corpo do pedido, as da pessoa escolhida e as do julgamento.
    private static List<FieldError> Recusas(AtribuirRecursoDoJulgamentoCommand command, AtoNoJulgamento ato, DestinoConferido destino,
        Result<TextoSensivel> justificativa) =>
    [
        .. RecusasDoPedido(command.DesignacaoId, justificativa),
        .. destino.Recusas,
        .. ato.Julgamento.ConferirAtribuicao(ato.Atuacao, command.AtribuicaoVistaId, destino.Designacao),
    ];

    private static IEnumerable<FieldError> RecusasDoPedido(Guid? designacaoId, Result<TextoSensivel> justificativa)
    {
        if (designacaoId is null)
        {
            yield return new("designacaoId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a pessoa que vai receber o recurso."));
        }

        if (justificativa.IsFailure) { yield return new("justificativa", justificativa.Error!); }
    }

    private static async Task<Result<ReciboDaAtribuicaoDoRecursoDto>> AtribuirAsync(AtribuirRecursoDoJulgamentoCommand command,
        AtoNoJulgamento ato, DesignacaoNaBanca destino, TextoSensivelCifrado cifrada, GravacaoDoJulgamento gravacao,
        CancellationToken cancellationToken)
    {
        Result<AtribuicaoDoJulgamento> atribuida = ato.Julgamento.Atribuir(ato.Atuacao, destino, command.AtribuicaoVistaId, cifrada);
        if (atribuida.IsFailure) { return Result<ReciboDaAtribuicaoDoRecursoDto>.ValidationFailure(atribuida.Errors); }

        Result gravado = await gravacao
            .GravarAtribuicaoAsync(ato.Julgamento, JulgamentoDeRecursoErrors.AtribuicaoMudou(), cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDaAtribuicaoDoRecursoDto>.Success(new(atribuida.Value!.Id))
            : Result<ReciboDaAtribuicaoDoRecursoDto>.Failure(gravado.Error!);
    }
}
