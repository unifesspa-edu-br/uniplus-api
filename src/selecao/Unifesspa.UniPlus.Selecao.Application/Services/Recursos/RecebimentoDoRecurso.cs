namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A versão recebida e se o pedido a criou; o reenvio do mesmo conteúdo devolve a que já estava gravada.</summary>
public sealed record VersaoRecebida(Guid PrazoDeRecursoId, string NumeroInscricao, VersaoDoRecurso Versao, bool Criada);

/// <summary>Recebe o recurso novo e a alteração dele, com os documentos de cada versão, sem confirmar a transação.</summary>
public sealed class RecebimentoDoRecurso(
    ConferenciaDoRecurso conferencia, IRecursosApresentados recursos, IDocumentosDoRecurso documentos, IComprovanteDaInscricaoRepository comprovantes,
    RegistroDosDocumentosReenviados reenviados)
{
    public async Task<Result<VersaoRecebida>> ApresentarAsync(PedidoDeRecurso pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        if (pedido.Situacao.Apresentado is { } apresentado)
        {
            Result<VersaoDoRecurso> repetida = apresentado.ApresentarDeNovo(pedido.Envio);
            return repetida.IsFailure
                ? Result<VersaoRecebida>.Failure(repetida.Error!)
                : Recebida(pedido, repetida.Value!, criada: false);
        }

        IReadOnlyList<FieldError> recusas = await conferencia.RecusasAsync(pedido, cancellationToken).ConfigureAwait(false);

        return recusas.Count > 0
            ? Result<VersaoRecebida>.ValidationFailure(recusas)
            : await GravarNovoAsync(pedido, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<VersaoRecebida>> AlterarAsync(PedidoDeRecurso pedido, PrecondicaoIfMatch precondicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(precondicao);
        DomainError? recusa = pedido.Situacao.Apresentado is { } apresentado
            ? RecusaDaPrecondicao(apresentado, pedido.Envio, precondicao)
            : ConsultaDoRecursoApresentado.NaoApresentado;

        return recusa is null
            ? await AlterarAsync(pedido, pedido.Situacao.Apresentado!, cancellationToken).ConfigureAwait(false)
            : Result<VersaoRecebida>.Failure(recusa);
    }

    private async Task<Result<VersaoRecebida>> AlterarAsync(PedidoDeRecurso pedido, RecursoApresentado apresentado, CancellationToken cancellationToken)
    {
        if (apresentado.JaTem(pedido.Envio))
        {
            return Recebida(pedido, apresentado.VersaoAtual, criada: false);
        }

        IReadOnlyList<FieldError> recusas = await conferencia.RecusasAsync(pedido, cancellationToken).ConfigureAwait(false);

        return recusas.Count > 0
            ? Result<VersaoRecebida>.ValidationFailure(recusas)
            : await GravarVersaoAsync(pedido, apresentado, cancellationToken).ConfigureAwait(false);
    }

    // Quem perdeu a resposta reenvia o mesmo conteúdo com a marca da versão anterior; a versão dele já é a que vale.
    private static DomainError? RecusaDaPrecondicao(RecursoApresentado apresentado, EnvioDoRecurso envio, PrecondicaoIfMatch precondicao) =>
        precondicao.Presente && apresentado.JaTem(envio) ? null : apresentado.RecusaDaPrecondicao(precondicao);

    private async Task<Result<VersaoRecebida>> GravarNovoAsync(PedidoDeRecurso pedido, CancellationToken cancellationToken)
    {
        Guid comprovanteId = await ObterComprovanteDaInscricaoAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        PreenchimentoDoRecurso? comDocumentos = await documentos
            .ObterPreenchimentoAsync(pedido.Inscricao.Id, pedido.Prazo.Id, cancellationToken).ConfigureAwait(false);
        Result<RecursoApresentado> novo = RecursoApresentado.Apresentar(
            pedido.Prazo, new(pedido.Inscricao.Id, pedido.NumeroDaInscricao, comprovanteId), pedido.Envio, pedido.Instante, comDocumentos?.RecursoId);
        if (novo.IsFailure)
        {
            return Result<VersaoRecebida>.ValidationFailure(novo.Errors);
        }

        await recursos.AdicionarAsync(novo.Value!, cancellationToken).ConfigureAwait(false);
        await reenviados.RegistrarAsync(pedido, novo.Value!.VersaoAtual, cancellationToken).ConfigureAwait(false);

        return Recebida(pedido, novo.Value.VersaoAtual, criada: true);
    }

    private async Task<Guid> ObterComprovanteDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        await comprovantes.ObterIdDoMaisRecenteAsync(inscricaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A inscrição enviada {inscricaoId} não tem comprovante.");

    private async Task<Result<VersaoRecebida>> GravarVersaoAsync(
        PedidoDeRecurso pedido, RecursoApresentado apresentado, CancellationToken cancellationToken)
    {
        Result<VersaoDoRecurso> versao = apresentado.Alterar(
            pedido.Prazo, pedido.NumeroDaInscricao, pedido.Envio, pedido.Instante);
        if (versao.IsFailure)
        {
            return Result<VersaoRecebida>.ValidationFailure(versao.Errors);
        }

        await recursos.AcrescentarVersaoAsync(apresentado, versao.Value!, cancellationToken).ConfigureAwait(false);
        await reenviados.RegistrarAsync(pedido, versao.Value!, cancellationToken).ConfigureAwait(false);

        return Recebida(pedido, versao.Value!, criada: true);
    }

    private static Result<VersaoRecebida> Recebida(PedidoDeRecurso pedido, VersaoDoRecurso versao, bool criada) =>
        Result<VersaoRecebida>.Success(new(pedido.Prazo.Id, pedido.NumeroDaInscricao, versao, criada));
}
