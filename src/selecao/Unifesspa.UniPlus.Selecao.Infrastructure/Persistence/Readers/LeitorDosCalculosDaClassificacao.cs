namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Conta no banco: as participações de um cálculo são dezenas de milhares e nenhuma é trazida.</summary>
public sealed class LeitorDosCalculosDaClassificacao(UniPlusDbContext dbContext) : ILeitorDosCalculosDaClassificacao
{
    public async Task<PaginaDeCalculosRegistrados> ListarAsync(
        Guid processoSeletivoId, string itemDoEdital, PedidoDaPaginaEmMemoria pagina, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pagina);
        OrderedKeysetPage<CalculoDaClassificacao> lida = await OrderedKeysetCursor.ApplyAsync(DoItem(processoSeletivoId, itemDoEdital),
            DoMaisRecenteAoMaisAntigo(processoSeletivoId, itemDoEdital), pagina.AfterSortKey, pagina.AfterId, pagina.Limit, pagina.Direction, cancellationToken)
            .ConfigureAwait(false);
        return new(lida.Items, lida.Previous, lida.Next);
    }

    public Task<int> ContarAsync(Guid processoSeletivoId, string itemDoEdital, CancellationToken cancellationToken) =>
        DoItem(processoSeletivoId, itemDoEdital).CountAsync(cancellationToken);

    public Task<CalculoDaClassificacao?> ObterSemQuantidadesAsync(
        Guid processoSeletivoId, string itemDoEdital, Guid calculoId, CancellationToken cancellationToken) =>
        DoItem(processoSeletivoId, itemDoEdital).SingleOrDefaultAsync(c => c.Id == calculoId, cancellationToken);

    public Task<Guid?> ObterVersaoDaConfiguracaoAsync(Guid processoSeletivoId, string itemDoEdital, Guid calculoId, CancellationToken cancellationToken) =>
        DoItem(processoSeletivoId, itemDoEdital).Where(c => c.Id == calculoId)
            .Select(static c => (Guid?)c.VersaoConfiguracaoId).SingleOrDefaultAsync(cancellationToken);

    public async Task<QuantidadesDoCalculo?> ObterAsync(Guid processoSeletivoId, string itemDoEdital, Guid calculoId, CancellationToken cancellationToken)
    {
        CalculoDaClassificacao? calculo = await ObterSemQuantidadesAsync(processoSeletivoId, itemDoEdital, calculoId, cancellationToken).ConfigureAwait(false);
        if (calculo is null) return null;
        IReadOnlyList<QuantidadesDaOferta> ofertas = await OfertasAsync(calculoId, cancellationToken).ConfigureAwait(false);
        return new(calculo, await TotaisAsync(calculo, ofertas, cancellationToken).ConfigureAwait(false), ofertas);
    }

    private IQueryable<CalculoDaClassificacao> DoItem(Guid processoSeletivoId, string itemDoEdital) =>
        dbContext.CalculosDaClassificacao.AsNoTracking().Where(c => c.ProcessoSeletivoId == processoSeletivoId && c.ItemDoEdital == itemDoEdital);

    private static KeysetSort<CalculoDaClassificacao> DoMaisRecenteAoMaisAntigo(Guid processoSeletivoId, string itemDoEdital) => new(
        [
            KeysetSortColumn<CalculoDaClassificacao>.For("ciclo", c => c.CicloDoItem, static c => NumeroDoCursor.Escrever(c.CicloDoItem), SortDirection.Descending),
            KeysetSortColumn<CalculoDaClassificacao>.For("numero", c => c.NumeroDoCalculo, static c => NumeroDoCursor.Escrever(c.NumeroDoCalculo), SortDirection.Descending),
        ],
        static (partes, id) => new { CicloDoItem = NumeroDoCursor.Ler(partes[0]), NumeroDoCalculo = NumeroDoCursor.Ler(partes[1]), Id = id },
        CondicoesDoFiltro.De(ParteDoFiltro.De(processoSeletivoId.ToString("D")), ParteDoFiltro.De(itemDoEdital)));

    private async Task<TotaisDoCalculoDto> TotaisAsync(CalculoDaClassificacao calculo, IReadOnlyList<QuantidadesDaOferta> ofertas, CancellationToken cancellationToken)
    {
        IQueryable<InscricaoNoCalculo> inscricoes = dbContext.InscricoesNoCalculo.AsNoTracking().Where(i => i.CalculoId == calculo.Id);
        VagasDaOfertaNoCalculo[] vagas = [.. ofertas.SelectMany(static oferta => oferta.Modalidades).Select(static modalidade => modalidade.Vagas)];
        return new(
            await inscricoes.CountAsync(cancellationToken).ConfigureAwait(false),
            await inscricoes.CountAsync(static i => i.TemVaga, cancellationToken).ConfigureAwait(false),
            calculo.Situacao == SituacaoDoCalculo.Concluido ? await EsperandoAsync(calculo.Id, cancellationToken).ConfigureAwait(false) : null,
            await inscricoes.CountAsync(static i => i.Sentido == SentidoDoMotivo.Desfavoravel, cancellationToken).ConfigureAwait(false),
            vagas.Sum(static item => item.SemCandidato),
            vagas.Sum(static item => item.EmDisputa + item.NaoCalculadas),
            ofertas.Count(static oferta => oferta.Situacao == SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate));
    }

    private Task<int> EsperandoAsync(Guid calculoId, CancellationToken cancellationToken) =>
        dbContext.ColocacoesNaListaDoCalculo.AsNoTracking().Where(c => c.CalculoId == calculoId)
            .Select(static c => c.InscricaoId).Distinct().CountAsync(cancellationToken);

    private async Task<IReadOnlyList<QuantidadesDaOferta>> OfertasAsync(Guid calculoId, CancellationToken cancellationToken)
    {
        ILookup<Guid, QuantidadesDaModalidade> modalidades = await ModalidadesAsync(calculoId, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, int> esperando = await dbContext.ColocacoesNaListaDoCalculo.AsNoTracking().Where(c => c.CalculoId == calculoId)
            .Select(static c => new { c.OfertaCursoOrigemId, c.InscricaoId }).Distinct().GroupBy(static c => c.OfertaCursoOrigemId)
            .ToDictionaryAsync(static grupo => grupo.Key, static grupo => grupo.Count(), cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, int> empates = await dbContext.ParticipacoesNoCalculo.AsNoTracking().Where(p => p.CalculoId == calculoId && p.EmpateSemCriterio != null)
            .Select(static p => new { p.OfertaCursoOrigemId, p.EmpateSemCriterio }).Distinct().GroupBy(static p => p.OfertaCursoOrigemId)
            .ToDictionaryAsync(static grupo => grupo.Key, static grupo => grupo.Count(), cancellationToken).ConfigureAwait(false);
        var ofertas = await dbContext.OfertasDoCalculo.AsNoTracking().Where(o => o.CalculoId == calculoId)
            .Select(static o => new { o.OfertaCursoOrigemId, o.Situacao }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. ofertas.Select(oferta => new QuantidadesDaOferta(oferta.OfertaCursoOrigemId, oferta.Situacao,
            esperando.GetValueOrDefault(oferta.OfertaCursoOrigemId), empates.GetValueOrDefault(oferta.OfertaCursoOrigemId), [.. modalidades[oferta.OfertaCursoOrigemId]]))];
    }

    private async Task<ILookup<Guid, QuantidadesDaModalidade>> ModalidadesAsync(Guid calculoId, CancellationToken cancellationToken)
    {
        var remanejadas = await dbContext.ClassificadosNasVagas.AsNoTracking().Where(v => v.CalculoId == calculoId && v.ModalidadeDaVaga != v.ModalidadeUtilizada)
            .GroupBy(static v => new { v.OfertaCursoOrigemId, v.ModalidadeDaVaga, v.ModalidadeUtilizada })
            .Select(static grupo => new { grupo.Key, Quantidade = grupo.Count() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var esperando = await dbContext.ColocacoesNaListaDoCalculo.AsNoTracking().Where(c => c.CalculoId == calculoId)
            .GroupBy(static c => new { c.OfertaCursoOrigemId, c.Modalidade })
            .Select(static grupo => new { grupo.Key, Quantidade = grupo.Count() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<VagasDaOfertaNoCalculo> vagas = await dbContext.VagasDasOfertasNoCalculo.AsNoTracking().Where(v => v.CalculoId == calculoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return vagas.ToLookup(static item => item.OfertaCursoOrigemId, item => new QuantidadesDaModalidade(item,
            remanejadas.Where(r => r.Key.OfertaCursoOrigemId == item.OfertaCursoOrigemId && r.Key.ModalidadeDaVaga == item.Modalidade).Sum(static r => r.Quantidade),
            remanejadas.Where(r => r.Key.OfertaCursoOrigemId == item.OfertaCursoOrigemId && r.Key.ModalidadeUtilizada == item.Modalidade).Sum(static r => r.Quantidade),
            esperando.Where(e => e.Key.OfertaCursoOrigemId == item.OfertaCursoOrigemId && e.Key.Modalidade == item.Modalidade).Sum(static e => e.Quantidade)));
    }
}
