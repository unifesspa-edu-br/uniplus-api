namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A entrada de toda mutação de um rascunho existente: exige a precondição, bloqueia a linha, confere que ela existe, que a
/// pessoa configura na unidade que ela tem agora e que o <c>If-Match</c> casa com a revisão que o bloqueio devolveu. Quem muta
/// o rascunho o recebe já conferido, sob o bloqueio.
/// </summary>
public sealed class BloqueioDoRascunhoDeProcessoSeletivo(
    IRascunhoDeProcessoSeletivoRepository rascunhos,
    IProcessoSeletivoRepository processos,
    IVerificadorDeAcesso verificador)
{
    public Task<Result<RascunhoDeProcessoSeletivo>> BloquearEConferirAsync(
        Guid id, PrecondicaoIfMatch precondicao, CancellationToken cancellationToken) =>
        BloquearEConferirAsync(id, precondicao, PermissaoSelecao.ProcessosConfigurar, cancellationToken);

    /// <summary>
    /// Como <see cref="BloquearEConferirAsync(Guid, PrecondicaoIfMatch, CancellationToken)"/>, reconferindo sob o bloqueio
    /// <paramref name="permissao"/> na unidade atual do rascunho: a publicação exige a de publicar, e salvar e excluir, a de configurar.
    /// </summary>
    public async Task<Result<RascunhoDeProcessoSeletivo>> BloquearEConferirAsync(
        Guid id, PrecondicaoIfMatch precondicao, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        Result exigida = RascunhoDeProcessoSeletivo.ExigirPrecondicao(precondicao);
        if (exigida.IsFailure)
        {
            return Result<RascunhoDeProcessoSeletivo>.ValidationFailure(exigida.Errors);
        }

        RascunhoDeProcessoSeletivo? rascunho = await rascunhos.ObterParaMutacaoAsync(id, cancellationToken).ConfigureAwait(false);
        return rascunho is null
            ? Result<RascunhoDeProcessoSeletivo>.Failure(await RecusaDaLinhaAusenteAsync(id, cancellationToken).ConfigureAwait(false))
            : await ConferirAcessoERevisaoAsync(rascunho, precondicao, permissao, cancellationToken).ConfigureAwait(false);
    }

    // O acesso vem antes da revisão: quem não alcança a unidade atual não aprende nada da linha, nem pelo 412.
    private async Task<Result<RascunhoDeProcessoSeletivo>> ConferirAcessoERevisaoAsync(
        RascunhoDeProcessoSeletivo rascunho, PrecondicaoIfMatch precondicao, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        Result acesso = await AcessoAoProcesso
            .ExigirNaUnidadeAtualAsync(verificador, permissao, rascunho.UnidadeAdministradoraOrigemId, rascunho.Id, cancellationToken)
            .ConfigureAwait(false);

        return acesso.IsFailure
            ? Result<RascunhoDeProcessoSeletivo>.Failure(acesso.Error!)
            : ConferirRevisao(rascunho, precondicao);
    }

    private static Result<RascunhoDeProcessoSeletivo> ConferirRevisao(RascunhoDeProcessoSeletivo rascunho, PrecondicaoIfMatch precondicao)
    {
        Result conferida = rascunho.ConferirPrecondicao(precondicao);
        return conferida.IsFailure
            ? Result<RascunhoDeProcessoSeletivo>.ValidationFailure(conferida.Errors)
            : Result<RascunhoDeProcessoSeletivo>.Success(rascunho);
    }

    private async Task<DomainError> RecusaDaLinhaAusenteAsync(Guid id, CancellationToken cancellationToken) =>
        await processos.ObterEstadoAsync(id, cancellationToken).ConfigureAwait(false) switch
        {
            { JaPublicado: true } => new DomainError(
                RascunhoDeProcessoSeletivoErrorCodes.JaPublicado,
                "O rascunho já foi publicado e virou o processo seletivo de mesmo identificador; consulte o processo publicado."),
            { JaPublicado: false } => new DomainError(
                RascunhoDeProcessoSeletivoErrorCodes.JaCadastrado,
                "O rascunho já foi cadastrado como o processo seletivo de mesmo identificador, que continua em rascunho; edite e publique pelo processo."),
            null => AcessoAoProcesso.NaoEncontrado(),
        };
}
