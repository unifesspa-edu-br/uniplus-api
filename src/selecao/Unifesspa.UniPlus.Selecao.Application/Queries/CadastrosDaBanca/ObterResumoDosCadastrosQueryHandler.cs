namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Wolverine.Attributes;

public static class ObterResumoDosCadastrosQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ResumoDosCadastrosDto>> Handle(
        ObterResumoDosCadastrosQuery query, AcessoAoCadastro acesso, ResumoDosCadastros resumo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(resumo);
        Result<LeitorDosCadastros> leitor = await acesso.IdentificarLeitorAsync(query.AtoAutorizado, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return leitor.IsFailure
            ? Result<ResumoDosCadastrosDto>.Failure(leitor.Error!)
            : await resumo.ResumirAsync(query.ProcessoSeletivoId, leitor.Value!, cancellationToken).ConfigureAwait(false);
    }
}
