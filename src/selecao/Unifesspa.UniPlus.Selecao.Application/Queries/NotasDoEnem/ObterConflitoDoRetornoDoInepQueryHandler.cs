namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Authorization.Abstractions;

public static class ObterConflitoDoRetornoDoInepQueryHandler
{
    public static async Task<Result<ConflitoDoRetornoDoInepDto>> Handle(ObterConflitoDoRetornoDoInepQuery query,
        ResolvedorDoEscopoDeNotasDoEnem escopos, ILeitorDosConflitosDoRetornoDoInep leitor,
        IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ListarConflitosDoRetornoDoInepQuery consulta = new(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.VersaoConfiguracaoAutorizadaId);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.ConsultarAsync(
            consulta, query.OcorrenciaId, escopos, leitor, verificador, cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? Result<ConflitoDoRetornoDoInepDto>.Failure(resultado.Error!) : Result<ConflitoDoRetornoDoInepDto>.Success(resultado.Value![0]);
    }
}
