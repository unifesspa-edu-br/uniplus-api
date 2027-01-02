namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;

/// <summary>
/// Handler da listagem de concessões. A borda já autorizou quem administra ou quem consulta as concessões; aqui a
/// permissão é decidida de novo antes de o banco ser lido: negada, a página sai vazia e a recusa é registrada; permitida,
/// cada concessão exibida entra na trilha de acesso antes de a página sair (ADR-0153). A mecânica de keyset vive no
/// repositório.
/// </summary>
public static class ListarConcessoesQueryHandler
{
    public static async Task<ListarConcessoesResult> Handle(ListarConcessoesQuery query, IConcessaoRepository repository, IVerificadorDeAcesso verificador,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        Validar(query, repository, verificador, timeProvider);
        (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso =
            await AcessoAConcessao.DecidirAsync(verificador, concessaoId: null, cancellationToken).ConfigureAwait(false);
        if (acesso.Permitida is null)
        {
            return new ListarConcessoesResult([], null, null);
        }

        DateTimeOffset agora = timeProvider.GetUtcNow();
        (IReadOnlyList<ConcessaoComPerfil> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) =
            await ListarAsync(query, repository, agora, cancellationToken).ConfigureAwait(false);
        await RegistrarAsync(verificador, acesso.Permitida, itens, cancellationToken).ConfigureAwait(false);
        return new ListarConcessoesResult([.. itens.Select(i => ConcessaoMapping.ToDto(i, agora, acesso.ComEmail))], anterior, proximo);
    }

    private static Task<(IReadOnlyList<ConcessaoComPerfil> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarAsync(
        ListarConcessoesQuery query, IConcessaoRepository repository, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        FiltroDeConcessoes filtro = new(query.PessoaEmissor, query.PessoaContaId, query.UnidadeId, query.PerfilId, query.Situacao, agora);

        return repository.ListarPaginadoAsync(filtro, query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken);
    }

    private static Task RegistrarAsync(
        IVerificadorDeAcesso verificador, DecisaoPermitida permitida, IReadOnlyList<ConcessaoComPerfil> itens,
        CancellationToken cancellationToken) =>
        itens.Count == 0
            ? Task.CompletedTask
            : verificador.RegistrarParaCadaAsync(
                permitida, ResourceTiposAutorizacao.Concessao, [.. itens.Select(static i => i.Id)], cancellationToken: cancellationToken);

    private static void Validar(
        ListarConcessoesQuery query, IConcessaoRepository repository,
        IVerificadorDeAcesso verificador, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }
}
