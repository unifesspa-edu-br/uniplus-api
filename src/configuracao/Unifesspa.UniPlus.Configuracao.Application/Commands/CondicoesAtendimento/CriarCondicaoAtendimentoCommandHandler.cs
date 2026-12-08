namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Cria o cadastro e reúne as recusas de campo e de unicidade dos valores aceitos.</summary>
public static class CriarCondicaoAtendimentoCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarCondicaoAtendimentoCommand command,
        ICondicaoAtendimentoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<CondicaoAtendimentoEspecializado> criar = CondicaoAtendimentoEspecializado.Criar(command.Codigo, command.Nome, command.Descricao);
        IReadOnlyList<FieldError> recusas = RecusasDoCadastro.Juntar(criar.Errors,
            await ConflitosDaCondicaoDeAtendimento.ConsultarAsync(command.Codigo, criar.Errors, null, repository, cancellationToken).ConfigureAwait(false));
        if (recusas.Count > 0)
        {
            return Result<Guid>.ValidationFailure(recusas);
        }

        return await GravarAsync(criar.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> GravarAsync(
        CondicaoAtendimentoEspecializado condicao, ICondicaoAtendimentoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await repository.AdicionarAsync(condicao, cancellationToken).ConfigureAwait(false);

        Result gravado = await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(
            unitOfWork, UniqueConstraintViolation.ConflitoDeUnicidade, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess ? Result<Guid>.Success(condicao.Id) : Result<Guid>.ValidationFailure(gravado.Errors);
    }
}
