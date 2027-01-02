namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler da trilha: lê a concessão, decide de novo a leitura dela e a registra antes de deixar com
/// <see cref="TrilhaDaConcessao"/> a montagem dos eventos e o registro da leitura das providências expostas nela. Sem a
/// permissão no instante da leitura, nenhum evento é montado e a recusa é registrada (ADR-0153).
/// </summary>
public static class ObterTrilhaDaConcessaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<EventoDaTrilhaDto>>> Handle(
        ObterTrilhaDaConcessaoQuery query,
        IConcessaoRepository repository,
        TrilhaDaConcessao trilha,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(trilha);
        ArgumentNullException.ThrowIfNull(verificador);

        ConcessaoComPerfil? item = await repository.ObterComPerfilAsync(query.Id, cancellationToken).ConfigureAwait(false);
        (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso =
            await AcessoAConcessao.DecidirAsync(verificador, item?.Id, cancellationToken).ConfigureAwait(false);

        return item is null || acesso.Permitida is null
            ? Result<IReadOnlyList<EventoDaTrilhaDto>>.Failure(AcessoAConcessao.Recusa(query.Id, acesso.Resultado))
            : await EntregarAsync(item, acesso.Permitida, trilha, verificador, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IReadOnlyList<EventoDaTrilhaDto>>> EntregarAsync(
        ConcessaoComPerfil item, DecisaoPermitida permitida, TrilhaDaConcessao trilha, IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        await verificador.RegistrarParaCadaAsync(
            permitida, ResourceTiposAutorizacao.Concessao, [item.Id], cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<EventoDaTrilhaDto>>.Success(
            await trilha.MontarAsync(item.Concessao, verificador, cancellationToken).ConfigureAwait(false));
    }
}
