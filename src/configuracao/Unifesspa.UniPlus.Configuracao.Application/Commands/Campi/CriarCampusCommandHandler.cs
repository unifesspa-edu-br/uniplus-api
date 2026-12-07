namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="CriarCampusCommand"/> (convention-based Wolverine):
/// valida o agregado (sem I/O), só então confere a unicidade da sigla entre
/// campi vivos, cria carimbando a proveniência do display cache
/// (<c>cidade_origem = "geo-api"</c>) + instante a partir do
/// <see cref="TimeProvider"/>, persiste e commita.
/// </summary>
/// <remarks>
/// A checagem de unicidade roda depois da validação de campo (não antes, como
/// no desenho anterior) — evita consultar o repositório com um comando que já
/// se sabe inválido por outro motivo (ADR-0125).
/// </remarks>
public static class CriarCampusCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarCampusCommand command,
        ICampusRepository repository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Result<Campus> montado = Montar(command, timeProvider.GetUtcNow());

        return montado.IsFailure
            ? Result<Guid>.ValidationFailure(montado.Errors)
            : await GravarAsync(montado.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // Campus.Criar roda mesmo quando o endereço falha (com endereco: null, que o domínio
    // trata como coerente) para que sigla, nome e cidade entrem no mesmo errors[].
    private static Result<Campus> Montar(CriarCampusCommand command, DateTimeOffset agora)
    {
        (IReadOnlyList<FieldError> enderecoErros, ReferenciaEnderecoGeo? endereco) =
            EnderecoGeoInputMapping.Resolver(command.Endereco, existente: null, agora);

        Result<Campus> campus = CriarAgregado(command, agora, enderecoErros.Count == 0 ? endereco : null);

        return enderecoErros.Count == 0
            ? campus
            : Result<Campus>.ValidationFailure([.. campus.Errors, .. enderecoErros]);
    }

    private static Result<Campus> CriarAgregado(CriarCampusCommand command, DateTimeOffset agora, ReferenciaEnderecoGeo? endereco) =>
        Campus.Criar(
            command.Sigla,
            command.Nome,
            command.CidadeCodigoIbge,
            command.CidadeNome,
            command.CidadeUf,
            ReferenciaCidadeGeo.OrigemGeoApi,
            agora,
            endereco,
            command.CodigoEmec);

    private static async Task<Result<Guid>> GravarAsync(
        Campus campus, ICampusRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (await repository.SiglaExisteEntreLivosAsync(campus.Sigla, null, cancellationToken).ConfigureAwait(false))
        {
            return Result<Guid>.ValidationFailure([RecusasDoCampus.SiglaJaExiste()]);
        }

        await repository.AdicionarAsync(campus, cancellationToken).ConfigureAwait(false);

        return await GravacaoDoCadastro.SalvarOuDevolverRecusaAsync(unitOfWork, UniqueConstraintViolation.RecusaDoIndiceViolado, cancellationToken).ConfigureAwait(false) is { } recusa
            ? Result<Guid>.ValidationFailure([recusa])
            : Result<Guid>.Success(campus.Id);
    }
}
