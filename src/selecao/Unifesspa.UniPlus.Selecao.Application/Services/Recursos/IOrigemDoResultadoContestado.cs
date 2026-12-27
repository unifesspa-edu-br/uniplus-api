namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A origem do resultado que o julgamento contesta.</summary>
public interface IOrigemDoResultadoContestado
{
    /// <summary>Se o resultado contestado é o que o sistema dá a quem não enviou os documentos.</summary>
    Task<Result<bool>> ContestaFaltaDeEnvioAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken);
}
