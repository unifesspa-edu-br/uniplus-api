namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O ciclo que a edição por dimensão e a retificação por documento compartilham: a recusa de estado que a operação traz, o plano
/// calculado sem efeito e a aplicação do plano aprovado.
/// </summary>
internal static class ExecucaoDaEdicao
{
    internal static Result PlanejarEAplicar<TPlano>(DomainError? bloqueio, Func<Result<TPlano>> planejar, Action<TPlano> aplicar)
    {
        Result<TPlano> plano = bloqueio is not null ? Result<TPlano>.Failure(bloqueio) : planejar();
        if (plano.IsSuccess)
        {
            aplicar(plano.Value!);
        }

        return plano.IsSuccess ? Result.Success() : Result.ValidationFailure(plano.Errors);
    }
}
