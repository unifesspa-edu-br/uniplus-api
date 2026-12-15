namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposProcesso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

internal static class GravacaoDaLista
{
    internal static DomainError NaoEncontrada() => new(ListaDeConferenciaErrorCodes.NaoEncontrada, "Lista de conferência não encontrada.");
    private static DomainError CodigoExistente() => new(ListaDeConferenciaErrorCodes.CodigoJaExiste, "Já existe uma lista com o código informado.");

    internal static async Task<Result<Guid>> CriarAsync(ListaDeConferencia lista, IListaDeConferenciaRepository repository, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        await repository.AdicionarAsync(lista, ct).ConfigureAwait(false);
        DomainError? recusa = await GravacaoDoCadastro.SalvarOuDevolverRecusaAsync(unitOfWork,
            static e => UniqueConstraintViolation.EhConflito(e, "ux_listas_de_conferencia_codigo") ? CodigoExistente() : null, ct).ConfigureAwait(false);
        return recusa is null ? Result<Guid>.Success(lista.Id) : Result<Guid>.Failure(recusa);
    }

    internal static async Task<Result> MutarAsync(Guid id, Func<ListaDeConferencia, Task<Result>> mutacao,
        IListaDeConferenciaRepository repository, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        ListaDeConferencia? lista = await repository.ObterPorIdAsync(id, ct).ConfigureAwait(false);
        if (lista is null) return Result.Failure(NaoEncontrada());
        Result resultado = await mutacao(lista).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return resultado;
        }
        await unitOfWork.SalvarAlteracoesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }
}
