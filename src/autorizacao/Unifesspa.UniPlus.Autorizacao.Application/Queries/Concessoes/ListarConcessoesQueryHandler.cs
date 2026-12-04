namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;

/// <summary>
/// Handler da listagem de concessões. A borda já autorizou quem administra ou quem consulta as concessões; aqui cada
/// concessão exibida entra na trilha de acesso pela permissão que autorizou, antes de a página sair (ADR-0153). A
/// mecânica de keyset vive no repositório.
/// </summary>
public static class ListarConcessoesQueryHandler
{
    public static async Task<ListarConcessoesResult> Handle(ListarConcessoesQuery query, IConcessaoRepository repository, IVerificadorDeAcesso verificador,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        Validar(query, repository, verificador, timeProvider);
        DateTimeOffset agora = timeProvider.GetUtcNow();
        (IReadOnlyList<ConcessaoComPerfil> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) =
            await ListarAsync(query, repository, agora, cancellationToken).ConfigureAwait(false);
        if (itens.Count == 0)
        {
            return new ListarConcessoesResult([], anterior, proximo);
        }
        (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso = await LiberarAsync(verificador, itens, cancellationToken).ConfigureAwait(false);
        return CriarResultado(itens, anterior, proximo, agora, acesso);
    }

    private static ListarConcessoesResult CriarResultado(
        IReadOnlyList<ConcessaoComPerfil> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo,
        DateTimeOffset agora, (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso) =>
        acesso.Permitida is null
            ? new ListarConcessoesResult([], null, null)
            : new ListarConcessoesResult([.. itens.Select(i => ConcessaoMapping.ToDto(i, agora, acesso.ComEmail))], anterior, proximo);

    private static Task<(IReadOnlyList<ConcessaoComPerfil> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarAsync(
        ListarConcessoesQuery query, IConcessaoRepository repository, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        FiltroDeConcessoes filtro = new(query.PessoaEmissor, query.PessoaContaId, query.UnidadeId, query.PerfilId, query.Situacao, agora);

        return repository.ListarPaginadoAsync(filtro, query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken);
    }

    private static Task<(DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado)> LiberarAsync(
        IVerificadorDeAcesso verificador, IReadOnlyList<ConcessaoComPerfil> itens, CancellationToken cancellationToken) =>
        AcessoAConcessao.LiberarAsync(verificador, [.. itens.Select(static i => i.Id)], cancellationToken);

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
