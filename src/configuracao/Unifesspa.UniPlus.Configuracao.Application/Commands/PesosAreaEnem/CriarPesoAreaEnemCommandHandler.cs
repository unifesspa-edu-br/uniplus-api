namespace Unifesspa.UniPlus.Configuracao.Application.Commands.PesosAreaEnem;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Cria o cadastro e reúne as recusas de campo e de unicidade dos valores aceitos.</summary>
public static class CriarPesoAreaEnemCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarPesoAreaEnemCommand command,
        IPesoAreaEnemRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<PesoAreaEnem> criar = PesoAreaEnem.Criar(command.Resolucao, command.GrupoCurso, AreasDoComando.ParaDominio(command.Areas), command.BaseLegal);
        IReadOnlyList<FieldError> recusas = RecusasDoCadastro.Juntar(criar.Errors,
            await ConferirCadastroAsync(command, criar.Errors, repository, cancellationToken).ConfigureAwait(false));
        if (recusas.Count > 0)
        {
            return Result<Guid>.ValidationFailure(recusas);
        }

        return await GravarAsync(criar.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<FieldError[]> ConferirCadastroAsync(
        CriarPesoAreaEnemCommand command, IReadOnlyList<FieldError> campos, IPesoAreaEnemRepository repository, CancellationToken cancellationToken)
    {
        string? resolucao = PesoAreaEnem.NormalizarResolucao(command.Resolucao);
        Result<GrupoCurso> grupo = GrupoCurso.Criar(command.GrupoCurso);
        if (resolucao is null || grupo.IsFailure)
        {
            return [];
        }

        return await RecusasDoCadastro.RepetidosAsync(campos,
            new ValorUnico(new("resolucao", UniqueConstraintViolation.ParJaExisteErro()), resolucao, null,
                valor => repository.ParExisteEntreVivosAsync(valor, grupo.Value!.Codigo, null, cancellationToken))).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> GravarAsync(
        PesoAreaEnem peso, IPesoAreaEnemRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await repository.AdicionarAsync(peso, cancellationToken).ConfigureAwait(false);

        Result gravado = await GravacaoDoCadastro.SalvarTraduzindoCorridaAsync(
            unitOfWork, UniqueConstraintViolation.ConflitoDeUnicidade, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess ? Result<Guid>.Success(peso.Id) : Result<Guid>.Failure(gravado.Error!);
    }
}
