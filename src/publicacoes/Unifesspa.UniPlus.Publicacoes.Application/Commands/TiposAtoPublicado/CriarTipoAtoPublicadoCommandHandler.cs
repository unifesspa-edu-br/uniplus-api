namespace Unifesspa.UniPlus.Publicacoes.Application.Commands.TiposAtoPublicado;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.Interfaces;
using Unifesspa.UniPlus.Publicacoes.Domain.ValueObjects;

/// <summary>
/// Handler do <see cref="CriarTipoAtoPublicadoCommand"/> (convention-based
/// Wolverine): confere a declaração por inteiro e, no mesmo lote, se nenhuma versão
/// viva do mesmo código intercepta a vigência informada, desde que o código e a vigência
/// tenham sido aceitos (a sobreposição entra por último). Sem recusas, cria o agregado,
/// persiste e commita.
/// </summary>
/// <remarks>
/// A consulta prévia dá a mensagem legível no caso comum; a exclusion constraint
/// fecha a corrida check-then-act. São papéis distintos, não duplicação: entre a
/// consulta e o <c>SaveChanges</c> cabe outra transação, e só o banco a vê.
/// </remarks>
public static class CriarTipoAtoPublicadoCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarTipoAtoPublicadoCommand command,
        ITipoAtoPublicadoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        List<FieldError> recusas = await ReunirRecusas(command.Declaracao(), repository, cancellationToken)
            .ConfigureAwait(false);
        return recusas.Count > 0
            ? Result<Guid>.ValidationFailure(recusas)
            : await Criar(command, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<List<FieldError>> ReunirRecusas(
        DeclaracaoDoTipoAtoPublicado declaracao, ITipoAtoPublicadoRepository repository,
        CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [.. TipoAtoPublicado.ValidarDeclaracao(declaracao).Errors];
        if (await ConferirSobreposicao(declaracao, recusas, repository, cancellationToken).ConfigureAwait(false)
            is { } sobreposicao)
        {
            recusas.Add(sobreposicao);
        }

        return recusas;
    }

    // Usa a declaração crua: sem recusa de código nem de vigência, o valor dela é o que o agregado vai gravar.
    private static async Task<FieldError?> ConferirSobreposicao(
        DeclaracaoDoTipoAtoPublicado declaracao, List<FieldError> recusas, ITipoAtoPublicadoRepository repository,
        CancellationToken cancellationToken)
    {
        if (!TipoAtoPublicado.CodigoAceito(recusas)
            || TipoAtoPublicado.JanelaAceita(declaracao, recusas) is not { } janela)
        {
            return null;
        }

        return await ConferenciaDaSobreposicaoDoTipoAtoPublicado.ConferirAsync(
            repository, declaracao.Codigo!, janela, null, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> Criar(
        CriarTipoAtoPublicadoCommand command, ITipoAtoPublicadoRepository repository, IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        TipoAtoPublicado tipo = TipoAtoPublicado.Criar(command.Declaracao()).Value!;
        await repository.AdicionarAsync(tipo, cancellationToken).ConfigureAwait(false);

        return await Salvar(unitOfWork, tipo, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> Salvar(
        IUnitOfWork unitOfWork, TipoAtoPublicado tipo, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ExclusionConstraintViolation.GetViolatedConstraint(ex) is { } constraint
            && ExclusionConstraintViolation.IsVigenciaConflict(constraint))
        {
            return DescartarAlteracoesComConflito(unitOfWork);
        }

        return Result<Guid>.Success(tipo.Id);
    }

    private static Result<Guid> DescartarAlteracoesComConflito(IUnitOfWork unitOfWork)
    {
        unitOfWork.DescartarAlteracoesNaoSalvas();
        return Result<Guid>.ValidationFailure([TipoAtoPublicado.RecusaDeVigenciaSobreposta()]);
    }
}
