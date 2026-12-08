namespace Unifesspa.UniPlus.Configuracao.Application.Commands.LocaisOferta;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarLocalOfertaCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarLocalOfertaCommand command,
        ILocalOfertaRepository repository,
        ICampusRepository campusRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(campusRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset agora = timeProvider.GetUtcNow();
        Result declaracao = ConferirDeclaracao(command, agora);

        return await AtualizarAsync(command, declaracao, repository, campusRepository, unitOfWork, agora, cancellationToken).ConfigureAwait(false);
    }

    private static Result ConferirDeclaracao(AtualizarLocalOfertaCommand command, DateTimeOffset agora)
    {
        (IReadOnlyList<FieldError> enderecoErros, ReferenciaEnderecoGeo? endereco) =
            EnderecoGeoInputMapping.Resolver(command.Endereco, existente: null, agora);

        Result declaracao = LocalOferta.ValidarDeclaracao(command.Declaracao(enderecoErros.Count == 0 ? endereco : null));
        FieldError[] erros = [.. declaracao.Errors, .. enderecoErros];

        return erros.Length > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    private static async Task<Result> AtualizarAsync(
        AtualizarLocalOfertaCommand command,
        Result declaracao, ILocalOfertaRepository repository,
        ICampusRepository campusRepository, IUnitOfWork unitOfWork, DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        LocalOferta? local = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        Result campus = local is null ? Result.Success() : await ConferirCampusResponsavelAsync(command, local, campusRepository, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = [.. declaracao.Errors, .. (campus.IsFailure ? [new FieldError("campusResponsavelId", campus.Error!)] : Array.Empty<FieldError>())];
        if (local is null)
            return RecusasDoCadastro.RegistroNaoEncontrado(recusas, new DomainError(LocalOfertaErrorCodes.NaoEncontrado, "Local de Oferta não encontrado."));
        return recusas.Length > 0 ? Result.ValidationFailure(recusas)
            : await GravarAsync(command, local, unitOfWork, agora, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> GravarAsync(
        AtualizarLocalOfertaCommand command, LocalOferta local, IUnitOfWork unitOfWork, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result atualizado = local.Atualizar(command.Declaracao(EnderecoPreservandoOInstante(command, local, agora)), agora);
        if (atualizado.IsFailure)
        {
            return atualizado;
        }

        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }

    private static async Task<Result> ConferirCampusResponsavelAsync(
        AtualizarLocalOfertaCommand command, LocalOferta local, ICampusRepository campusRepository, CancellationToken cancellationToken)
    {
        return command.CampusResponsavelId is { } campusId && campusId != local.CampusResponsavelId
            ? await CampusResponsavelDoLocal.ConferirAsync(campusId, campusRepository, cancellationToken).ConfigureAwait(false)
            : Result.Success();
    }

    // O formato do endereço já foi confirmado na conferência prévia, com a mesma declaração e o mesmo instante: esta resolução
    // só existe para preservar o instante da cópia da cidade ou do endereço quando o conteúdo do endereço não muda.
    private static ReferenciaEnderecoGeo? EnderecoPreservandoOInstante(
        AtualizarLocalOfertaCommand command, LocalOferta local, DateTimeOffset agora)
    {
        (IReadOnlyList<FieldError> enderecoErros, ReferenciaEnderecoGeo? endereco) =
            EnderecoGeoInputMapping.Resolver(command.Endereco, local.Endereco, agora);

        return enderecoErros.Count == 0 ? endereco : null;
    }
}
