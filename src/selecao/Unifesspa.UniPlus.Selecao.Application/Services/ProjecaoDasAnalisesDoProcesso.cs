namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que quem cuida das bancas lê das análises do processo inteiro.</summary>
internal static class ProjecaoDasAnalisesDoProcesso
{
    internal static AnalisesComBancasDoProcessoDto Da(AnalisesDoProcessoPorUnidade doProcesso) => new(
        [.. doProcesso.Fases.SelectMany(fase => fase.PorUnidade.Analises
            .Select(item => Analise(fase.Fase, item, doProcesso.NomesDasEtapas)))]);

    private static AnaliseComBancasDoProcessoDto Analise(
        FaseCronograma fase, AnaliseNaUnidade item, IReadOnlyDictionary<Guid, string> nomesDasEtapas) => new(
        new(fase.Id, fase.Codigo, fase.TipoFaseNome, fase.OrganizadaEmChamadas),
        item.Analise.EtapaId is Guid etapa ? new(etapa, nomesDasEtapas[etapa]) : null,
        new(item.DadosDaUnidade.Sigla, item.DadosDaUnidade.Nome),
        item.Analise.PrimeiraBancaId,
        item.Analise.Tipo.Nome,
        item.Analise.Categorias,
        item.Analise.Modalidades,
        [.. item.Analise.Bancas.Select(static (banca, posicao) => new BancaDaAnaliseNoProcessoDto(banca.Id, posicao + 1))]);
}
