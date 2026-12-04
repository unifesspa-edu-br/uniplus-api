namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.DivulgacaoProvisoria;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.DivulgacaoProvisoria;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class ItensProvisoriosDaVitrine
{
    internal static List<CertameNaVitrineDto> Filtrados(FiltroDosCertamesPublicados filtro) =>
        filtro.Situacao is null or SituacaoDoCertame.EmBreve
            ? [.. ProcessosDivulgadosProvisoriamente.Todos.Where(p => Corresponde(p, filtro)).Select(ParaItem)]
            : [];

    internal static int Contagem(FiltroDosCertamesPublicados filtro) =>
        ProcessosDivulgadosProvisoriamente.Todos.Count(p => Corresponde(p, filtro));

    private static bool Corresponde(ProcessoDivulgadoProvisoriamente processo, FiltroDosCertamesPublicados filtro) =>
        (string.IsNullOrEmpty(filtro.Modalidade) || processo.ModalidadesOfertadas.Contains(filtro.Modalidade))
        && (filtro.Busca is null || FormaParaComparacao.De(processo.Nome).Contains(filtro.Busca.Normalizado, StringComparison.Ordinal)
            || FormaParaComparacao.De(processo.NumeroDoEdital).Contains(filtro.Busca.Normalizado, StringComparison.Ordinal));

    private static CertameNaVitrineDto ParaItem(ProcessoDivulgadoProvisoriamente processo) => new(
        processo.ProcessoSeletivoId, processo.IdentificadorLegivel, processo.NumeroDoEdital, processo.Nome,
        new TipoCatalogadoCertameDto(processo.TipoProcessoCodigo, processo.TipoProcessoNome), processo.ModalidadesOfertadas,
        processo.InscricoesDe, processo.InscricoesAte, CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.EmBreve),
        processo.TotalDeVagas);
}
