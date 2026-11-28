namespace Unifesspa.UniPlus.Configuracao.Application.Commands.PrecedenciasFase;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="CriarPrecedenciaFaseCommand"/> (convention-based
/// Wolverine). Valida os dois códigos (formato, conjunto canônico, self-loop —
/// nenhuma depende do grafo) antes de qualquer I/O, via
/// <see cref="PrecedenciaFase.ValidarCodigos"/>: com código inválido, o pedido nunca
/// trava o grafo nem consulta o repositório. Com os códigos válidos, trava o grafo para
/// escrita, carrega o grafo vigente (arestas vivas) e o passa como parâmetro
/// para a factory <see cref="PrecedenciaFase.Criar"/> — o domínio não
/// navega/consulta (ADR-0042); a falta da sobreposição e as guardas de aresta duplicada e
/// ciclo (422) são conferidas lá, juntas, porque as guardas dependem do grafo vigente.
/// </summary>
public static class CriarPrecedenciaFaseCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarPrecedenciaFaseCommand command,
        IPrecedenciaFaseRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<(string Antecessora, string Sucessora)> codigos =
            PrecedenciaFase.ValidarCodigos(command.AntecessoraCodigo, command.SucessoraCodigo);

        return codigos.IsFailure
            ? Result<Guid>.ValidationFailure([.. codigos.Errors, .. PrecedenciaFase.ConferirSobreposicao(command.PermiteSobreposicao).Errors])
            : await CriarEGravarAsync(command, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> CriarEGravarAsync(
        CriarPrecedenciaFaseCommand command,
        IPrecedenciaFaseRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PrecedenciaFase> arestasVivas = await LerOGrafoTravadoAsync(repository, cancellationToken).ConfigureAwait(false);

        Result<PrecedenciaFase> arestaResult = PrecedenciaFase.Criar(
            command.AntecessoraCodigo,
            command.SucessoraCodigo,
            command.PermiteSobreposicao,
            arestasVivas);

        return arestaResult.IsFailure
            ? Result<Guid>.ValidationFailure(arestaResult.Errors)
            : await GravarAsync(arestaResult.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // Serializa contra outra escrita concorrente no grafo ANTES de ler as
    // arestas vivas — sem isso, duas arestas distintas (ex. A→B e B→A)
    // podem cada uma passar a guarda de ciclo vendo o grafo sem a aresta da
    // outra e juntas formarem um ciclo que a UNIQUE de par não protege.
    private static async Task<IReadOnlyList<PrecedenciaFase>> LerOGrafoTravadoAsync(
        IPrecedenciaFaseRepository repository, CancellationToken cancellationToken)
    {
        await repository.TravarGrafoParaEscritaAsync(cancellationToken).ConfigureAwait(false);

        return await repository.ListarVivasAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> GravarAsync(
        PrecedenciaFase aresta,
        IPrecedenciaFaseRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        await repository.AdicionarAsync(aresta, cancellationToken).ConfigureAwait(false);

        return await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false)
            ? Result<Guid>.Success(aresta.Id)
            : Result<Guid>.Failure(new DomainError(
                PrecedenciaFaseErrorCodes.ArestaDuplicada,
                "Já existe uma aresta de precedência viva com este par de fases."));
    }

    // Corrida entre ListarVivasAsync e o INSERT (check-then-act): o índice
    // único parcial dispara 23505 e viramos o mesmo ArestaDuplicada do
    // caminho não-race — 422 consistente. O filtro do `when` garante que
    // outras exceções propagam intactas.
    private static async Task<bool> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (UniqueConstraintViolation.GetViolatedConstraint(ex) is { } constraint
            && UniqueConstraintViolation.IsParConflict(constraint))
        {
            return false;
        }
    }
}
