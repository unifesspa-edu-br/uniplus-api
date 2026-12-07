namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// O catálogo de dados e os tipos de documento vivos, lidos uma só vez: as verificações e os resolvedores que congelam
/// vocabulário compartilham esta leitura, porque duas abririam o intervalo para uma conferência aprovar sobre um
/// catálogo e um resolvedor congelar sobre outro.
/// </summary>
internal sealed record CatalogoVivo(
    IReadOnlyList<DadoCandidatoView> Dados,
    IReadOnlyDictionary<string, DadoCandidatoView> PorCodigo,
    DadosDeModalidade DadosDeModalidade,
    IReadOnlyDictionary<string, string> DescricoesDasModalidades,
    IReadOnlyDictionary<Guid, TipoDocumentoView> TiposVivos,
    IReadOnlyList<ModeloDeDocumentoAtivoView> ModelosAtivos,
    IReadOnlyDictionary<Guid, string> NomesDasFases);

/// <summary>Lê o catálogo de dados e os tipos de documento vivos, uma só vez por operação.</summary>
public sealed class ConferenciaDoCatalogoEDaProtecao(IDadoCandidatoReader dados, ITipoDocumentoReader tiposDeDocumento, ITipoFaseReader fases, IModalidadeReader modalidades, IModeloDeDocumentoAtivoReader modelos)
{
    internal async Task<CatalogoVivo> LerAsync(ProcessoSeletivo processo, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> catalogoDeDados = await dados.ListarAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, TipoDocumentoView> tiposVivos = await ProtecaoVigenteDasExigenciasDoProcesso.LerTiposVivosAsync(processo, tiposDeDocumento, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<TipoFaseView> fasesVivas = await fases.ListarVivasPorCodigosAsync(
            [.. processo.CronogramaFases.Select(static fase => fase.Codigo).Distinct(StringComparer.Ordinal)], cancellationToken).ConfigureAwait(false);

        return new CatalogoVivo(
            catalogoDeDados,
            catalogoDeDados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal),
            VocabularioDeDados.ComValoresDeModalidade(catalogoDeDados),
            await DescricoesDasModalidades.LerAsync(modalidades, cancellationToken).ConfigureAwait(false),
            tiposVivos,
            processo.DocumentosExigidos.Count == 0 ? [] : await modelos.ListarAtivosComArquivoNoAcervoAsync(cancellationToken).ConfigureAwait(false),
            fasesVivas.ToDictionary(static fase => fase.Id, static fase => fase.Nome));
    }
}
