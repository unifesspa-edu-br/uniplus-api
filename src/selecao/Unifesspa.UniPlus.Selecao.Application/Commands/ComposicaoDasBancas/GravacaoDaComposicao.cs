namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class GravacaoDaComposicao
{
    public static PessoaDaBanca Autor(IUserContext usuario, string? nome = null) => new(usuario.Issuer!, usuario.UserId!, nome);

    public static async Task<Result> GravarAsync(IUnitOfWork unidade, CancellationToken cancellationToken)
    {
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (OptimisticConcurrencyViolation.Is(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result.Failure(ComposicaoDaBancaErrors.ConflitoDeConcorrencia());
        }
    }
}
