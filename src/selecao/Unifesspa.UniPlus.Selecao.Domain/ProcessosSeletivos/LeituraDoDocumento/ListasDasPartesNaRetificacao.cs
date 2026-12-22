namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Casa cada fase e etapa da configuração retificada com a que o documento enviado traz, pela chave.</summary>
internal static class ListasDasPartesNaRetificacao
{
    internal static IEnumerable<(string Lugar, FaseCronograma Fase, FaseNoDocumento Enviada)> FasesDoDocumento(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao) =>
        from par in configuracao.Cronograma.CronogramaFases.Select(static (fase, posicao) => (Fase: fase, Posicao: posicao))
        let enviada = documento.Fases.FirstOrDefault(fase => fase.Chave == par.Fase.Chave.Valor)
        where enviada is not null
        select ($"{CronogramaDoProcesso.ListaDasFases}[{par.Posicao}]", par.Fase, enviada);

    internal static IEnumerable<(string Lugar, EtapaProcesso Etapa, EtapaNoDocumento Enviada)> EtapasDoDocumento(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao) =>
        from par in configuracao.Avaliacao.Etapas.Select(static (etapa, posicao) => (Etapa: etapa, Posicao: posicao))
        let enviada = documento.Etapas.FirstOrDefault(etapa => etapa.Chave == par.Etapa.Chave.Valor)
        where enviada is not null
        select ($"{ListasDasEtapas.ListaDasEtapas}[{par.Posicao}]", par.Etapa, enviada);

    /// <summary>A origem das listas dadas; a fase e a etapa novas já têm a origem delas na leitura das inclusões.</summary>
    internal static OrigemNoDocumento Origem(IEnumerable<(string Lista, IReadOnlyList<int> Posicoes)> listas, OrigemNoDocumento? dasInclusoes) =>
        OrigemNoDocumento.DasPosicoes(listas.Where(item => dasInclusoes?.TemLista(item.Lista) != true)
            .ToDictionary(static item => item.Lista, static item => item.Posicoes, StringComparer.Ordinal));
}
