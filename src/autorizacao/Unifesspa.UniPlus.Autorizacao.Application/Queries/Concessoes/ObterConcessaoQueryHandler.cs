namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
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
        if (item is null)
        {
            return Result<ConcessaoDto>.Failure(ConcessaoHandlerErros.NaoEncontrada(query.Id));
        }
        (DecisaoPermitida? Permitida, bool ComEmail) acesso =
            await AcessoAConcessao.LiberarAsync(verificador, [item.Id], cancellationToken).ConfigureAwait(false);
        return CriarResultado(query, item, timeProvider, acesso);
    }

    private static Result<ConcessaoDto> CriarResultado(
        ObterConcessaoQuery query, ConcessaoComPerfil item, TimeProvider timeProvider,
        (DecisaoPermitida? Permitida, bool ComEmail) acesso) =>
        acesso.Permitida is null
            ? Result<ConcessaoDto>.Failure(ConcessaoHandlerErros.NaoEncontrada(query.Id))
            : Result<ConcessaoDto>.Success(ConcessaoMapping.ToDto(item, timeProvider.GetUtcNow(), acesso.ComEmail));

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
