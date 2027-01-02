namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Instalacoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;

/// <summary>
/// Handler da listagem das tentativas sem pendência. A permissão é decidida de novo antes de o banco ser lido: negada, a
/// página sai vazia e a recusa é registrada; permitida, cada tentativa exibida entra na trilha de acesso antes de a
/// página sair (ADR-0153). A mecânica de keyset vive no repositório.
/// </summary>
public static class ListarTentativasSemPendenciaQueryHandler
{
    public static async Task<ListarTentativasSemPendenciaResult> Handle(
        ListarTentativasSemPendenciaQuery query,
        IInstalacaoRepository repository,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(verificador);

        (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso = await AcessoAConcessao.DecidirAsync(
            verificador, resourceId: null, cancellationToken, ResourceTiposAutorizacao.Instalacao).ConfigureAwait(false);

        return acesso.Permitida is null
            ? new ListarTentativasSemPendenciaResult([], null, null)
            : await EntregarPaginaAsync(query, repository, verificador, acesso.Permitida, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ListarTentativasSemPendenciaResult> EntregarPaginaAsync(
        ListarTentativasSemPendenciaQuery query, IInstalacaoRepository repository, IVerificadorDeAcesso verificador,
        DecisaoPermitida permitida, CancellationToken cancellationToken)
    {
        (IReadOnlyList<TentativaDeInstalacao> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository
            .ListarTentativasSemPendenciaAsync(query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken)
            .ConfigureAwait(false);
        await RegistrarAsync(verificador, permitida, itens, cancellationToken).ConfigureAwait(false);

        return new ListarTentativasSemPendenciaResult([.. itens.Select(InstalacaoMapping.ToDto)], anterior, proximo);
    }

    private static Task RegistrarAsync(
        IVerificadorDeAcesso verificador, DecisaoPermitida permitida, IReadOnlyList<TentativaDeInstalacao> itens,
        CancellationToken cancellationToken) =>
        itens.Count == 0
            ? Task.CompletedTask
            : verificador.RegistrarParaCadaAsync(
                permitida, ResourceTiposAutorizacao.TentativaDeInstalacao, [.. itens.Select(static t => t.Id)], cancellationToken: cancellationToken);
}
