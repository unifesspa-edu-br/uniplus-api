namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Handler da leitura de uma concessão pelo Id.</summary>
public static class ObterConcessaoQueryHandler
{
    public static async Task<Result<ConcessaoDto>> Handle(
        ObterConcessaoQuery query, IConcessaoRepository repository, IVerificadorDeAcesso verificador,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        Validar(query, repository, verificador, timeProvider);
        ConcessaoComPerfil? item = await repository.ObterComPerfilAsync(query.Id, cancellationToken).ConfigureAwait(false);
        (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso =
            await AcessoAConcessao.DecidirAsync(verificador, item?.Id, cancellationToken).ConfigureAwait(false);
        if (item is null || acesso.Permitida is null)
        {
            return Result<ConcessaoDto>.Failure(AcessoAConcessao.Recusa(query.Id, acesso.Resultado));
        }

        await verificador.RegistrarParaCadaAsync(
            acesso.Permitida, ResourceTiposAutorizacao.Concessao, [item.Id], cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result<ConcessaoDto>.Success(ConcessaoMapping.ToDto(item, timeProvider.GetUtcNow(), acesso.ComEmail));
    }

    private static void Validar(
        ObterConcessaoQuery query, IConcessaoRepository repository,
        IVerificadorDeAcesso verificador, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }
}
