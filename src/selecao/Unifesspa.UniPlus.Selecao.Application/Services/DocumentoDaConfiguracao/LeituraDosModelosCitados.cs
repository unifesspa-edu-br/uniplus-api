namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// Lê, numa consulta só, os modelos de documento que as exigências citam e que foram enviados ao dono do documento. O modelo de outro
/// dono não é devolvido, e por isso a leitura da exigência o trata como inexistente, sem revelar que ele existe.
/// </summary>
public sealed class LeituraDosModelosCitados(IModeloDeDocumentoRepository modelos)
{
    internal async Task<IReadOnlyDictionary<Guid, ModeloDeDocumento>> LerAsync(
        Guid donoId, DeclaracoesDoDocumento declaracoes, CancellationToken cancellationToken)
    {
        Guid[] citados = [.. (declaracoes.Exigencias?.Exigencias ?? []).Select(static exigencia => exigencia.ModeloId).OfType<Guid>().Distinct()];

        return citados.Length == 0
            ? new Dictionary<Guid, ModeloDeDocumento>()
            : (await modelos.ListarDoProcessoAsync(donoId, citados, cancellationToken).ConfigureAwait(false)).ToDictionary(static modelo => modelo.Id);
    }
}
