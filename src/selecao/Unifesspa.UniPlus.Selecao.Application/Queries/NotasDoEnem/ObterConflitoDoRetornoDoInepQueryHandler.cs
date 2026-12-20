namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services;

public static class ObterConflitoDoRetornoDoInepQueryHandler
{
    public static async Task<Result<ConflitoDoRetornoDoInepDto>> Handle(ObterConflitoDoRetornoDoInepQuery query,
        ConsultaDosConflitosDoInep consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        ListarConflitosDoRetornoDoInepQuery pedido = new(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.VersaoConfiguracaoAutorizadaId);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await consulta.ConsultarAsync(
            pedido, query.OcorrenciaId, cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? Result<ConflitoDoRetornoDoInepDto>.Failure(resultado.Error!) : Result<ConflitoDoRetornoDoInepDto>.Success(resultado.Value![0]);
    }
}
