namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>Lê as partes publicadas necessárias à retificação.</summary>
public sealed class ReinclusoesDaRetificacao(ExigenciasEFormulariosJaPublicados publicadas, ComparacaoComAVersaoBase comparacao)
{
    internal async Task<Result<ReinclusoesLidas>> LerAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase, Guid processoId, CancellationToken cancellationToken)
    {
        bool exigenciasIncluidas = documento.Alteracoes.ChavesDasExigencias(TipoDaAlteracao.ParteIncluida).Count > 0;
        bool formulariosIncluidos = documento.Alteracoes.ChavesDosFormulariosIncluidos().Count > 0;
        if (!documento.Alteracoes.MudamAsExigencias && !formulariosIncluidos)
            return Result<ReinclusoesLidas>.Success(new(documento, new Dictionary<string, ExigenciaJaPublicada>(StringComparer.Ordinal)));
        Result<PartesJaPublicadasLidas> lidas = await publicadas.LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<ReinclusoesLidas>.Failure(lidas.Error!);
        if (exigenciasIncluidas || formulariosIncluidos)
            documento = documento with { Alteracoes = comparacao.CompararComAsJaPublicadas(versaoBase, documento.Enviado, lidas.Value!, documento.Alteracoes) };
        return Result<ReinclusoesLidas>.Success(new(documento, lidas.Value!.Exigencias));
    }
}

internal sealed record ReinclusoesLidas(DocumentoDaRetificacao Documento, IReadOnlyDictionary<string, ExigenciaJaPublicada> Exigencias);
