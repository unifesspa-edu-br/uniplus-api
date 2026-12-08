namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDeficiencia;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Cria o cadastro e reúne as recusas de campo e de unicidade dos valores aceitos.</summary>
public static class CriarTipoDeficienciaCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarTipoDeficienciaCommand command,
        ITipoDeficienciaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<TipoDeficiencia> criar = TipoDeficiencia.Criar(command.Codigo, command.Nome, command.Descricao, command.Permanente);
        IReadOnlyList<FieldError> recusas = RecusasDoCadastro.Juntar(criar.Errors,
            await ConflitosDoTipoDeDeficiencia.ConsultarAsync(command.Codigo, command.Nome, criar.Errors, null, repository, cancellationToken).ConfigureAwait(false));
        if (recusas.Count > 0)
        {
            return Result<Guid>.ValidationFailure(recusas);
        }

        return await GravarAsync(criar.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> GravarAsync(
        TipoDeficiencia tipo, ITipoDeficienciaRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await repository.AdicionarAsync(tipo, cancellationToken).ConfigureAwait(false);

        Result gravado = await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(
            unitOfWork, UniqueConstraintViolation.ConflitoDeUnicidade, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess ? Result<Guid>.Success(tipo.Id) : Result<Guid>.ValidationFailure(gravado.Errors);
    }
}
