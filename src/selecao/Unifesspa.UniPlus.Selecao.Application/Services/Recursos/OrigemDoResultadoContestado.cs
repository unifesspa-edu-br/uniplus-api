namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Lê a origem do resultado do último ato contestado no julgamento.</summary>
public sealed class OrigemDoResultadoContestado(RecursosReunidosNoJulgamento recursos, LeituraDaPessoaNasBancas leitura)
    : IOrigemDoResultadoContestado
{
    /// <inheritdoc />
    public async Task<Result<bool>> ContestaFaltaDeEnvioAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        if (julgamento.ChamadaId is null || julgamento.TipoDeDecisao != TipoMotivoDeDecisao.AnaliseDocumental)
        { return Result<bool>.Success(false); }
        Result<IReadOnlyList<RecursoReunido>> reunidos = await recursos.ListarAsync(julgamento, cancellationToken).ConfigureAwait(false);
        if (reunidos.IsFailure) { return Result<bool>.Failure(reunidos.Error!); }
        ResultadoRecorrivel resultado = RecursosReunidosNoJulgamento.DoUltimoAto(reunidos.Value!).Resultado;
        IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas = await leitura
            .LinhasDoAtoAsync(resultado.Ato, julgamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        return Result<bool>.Success(linhas.Any(linha => linha.RepresentaResultadoSemEnvio(julgamento.TipoDeDecisao)));
    }
}
