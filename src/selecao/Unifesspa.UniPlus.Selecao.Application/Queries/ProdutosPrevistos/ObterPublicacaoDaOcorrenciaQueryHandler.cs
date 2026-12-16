namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public static class ObterPublicacaoDaOcorrenciaQueryHandler
{
    public static Task<Result<IReadOnlyList<AtoDoProcessoDto>>> Handle(
        ObterPublicacaoDaOcorrenciaQuery query, LeituraDaPublicacaoDaOcorrencia leitura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(leitura);
        return leitura.LerAsync(query.ProcessoSeletivoId, query.ProdutoId, query.ChamadaId, query.BancaId, query.Ciclo, cancellationToken);
    }
}

public static class ObterPublicacaoConsolidadaQueryHandler
{
    public static Task<Result<IReadOnlyList<AtoDoProcessoDto>>> Handle(
        ObterPublicacaoConsolidadaQuery query, LeituraDaPublicacaoDaOcorrencia leitura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(leitura);
        return leitura.LerAsync(query.ProcessoSeletivoId, query.ProdutoId, query.ChamadaId, null, query.Ciclo, cancellationToken);
    }
}
