namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Kernel.Results;

public static class AnalisarRetificacaoQueryHandler
{
    public static Task<Result<AnaliseDaRetificacaoDto>> Handle(
        AnalisarRetificacaoQuery query, AnaliseDaRetificacao analise, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(analise);
        return analise.AnalisarAsync(query, cancellationToken);
    }
}
