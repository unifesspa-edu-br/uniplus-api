namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Kernel.Results;

using Wolverine.Attributes;

public static class AnalisarRetificacaoQueryHandler
{
    [NonTransactional]
    public static Task<Result<AnaliseDaRetificacaoDto>> Handle(
        AnalisarRetificacaoQuery query, AnaliseDaRetificacao analise, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(analise);
        return analise.AnalisarAsync(query, cancellationToken);
    }
}
