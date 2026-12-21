namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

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
    IReadOnlyDictionary<Guid, string> NomesDasFases)
{
    internal IReadOnlyDictionary<Guid, string> NomesDosTiposDeBanca { get; init; } = new Dictionary<Guid, string>();
}

/// <summary>Lê o catálogo de dados e os tipos de documento vivos, uma só vez por operação.</summary>
public sealed class ConferenciaDoCatalogoEDaProtecao(IDadoCandidatoReader dados, ITipoDocumentoReader tiposDeDocumento, ITipoFaseReader fases, IModalidadeReader modalidades, IModeloDeDocumentoAtivoReader modelos, ITipoBancaReader tiposDeBanca)
{
    internal async Task<CatalogoVivo> LerAsync(ProcessoSeletivo processo, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> catalogoDeDados = await dados.ListarAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, TipoDocumentoView> tiposVivos = await ProtecaoVigenteDasExigenciasDoProcesso.LerTiposVivosAsync(processo, tiposDeDocumento, cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<Guid, string> nomesDasFases = await NomesDasFasesAsync(processo, cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<Guid, string> nomesDasBancas = await NomesDasBancasAsync(processo, cancellationToken).ConfigureAwait(false);

        return new CatalogoVivo(
            catalogoDeDados, catalogoDeDados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal),
            VocabularioDeDados.ComValoresDeModalidade(catalogoDeDados), await DescricoesDasModalidades.LerAsync(modalidades, cancellationToken).ConfigureAwait(false),
            tiposVivos,
            processo.DocumentosExigidos.Count == 0 ? [] : await modelos.ListarAtivosComArquivoNoAcervoAsync(cancellationToken).ConfigureAwait(false),
            nomesDasFases)
        { NomesDosTiposDeBanca = nomesDasBancas };
    }

    private async Task<IReadOnlyDictionary<Guid, string>> NomesDasFasesAsync(ProcessoSeletivo processo, CancellationToken cancellationToken)
    {
        IReadOnlyList<TipoFaseView> vivas = await fases.ListarVivasPorCodigosAsync(
            [.. processo.CronogramaFases.Select(static fase => fase.Codigo).Distinct(StringComparer.Ordinal)], cancellationToken).ConfigureAwait(false);
        return vivas.ToDictionary(static fase => fase.Id, static fase => fase.Nome);
    }

    private async Task<IReadOnlyDictionary<Guid, string>> NomesDasBancasAsync(ProcessoSeletivo processo, CancellationToken cancellationToken)
    {
        string[] codigos = processo.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas.Select(static banca => banca.Tipo.Codigo))
            .Concat(processo.Etapas.SelectMany(static etapa => etapa.Bancas.Select(static banca => banca.Tipo.Codigo)))
            .Select(static codigo => codigo.Codigo()).Distinct(StringComparer.Ordinal).ToArray();
        IReadOnlyList<TipoBancaView> bancas = codigos.Length == 0 ? [] : await tiposDeBanca.ListarVivosPorCodigosAsync(codigos, cancellationToken).ConfigureAwait(false);
        return bancas.ToDictionary(static banca => banca.Id, static banca => banca.Nome);
    }

}
