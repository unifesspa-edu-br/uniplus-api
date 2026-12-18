namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Bancas;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal static class ListasVaziasDaVersaoPublicada
{
    internal static ListasVaziasJaGravadas De(ConfiguracaoPublicada configuracao) => ListasVaziasJaGravadas.De(
        configuracao.Avaliacao.Etapas.SelectMany(static etapa => Condicoes(etapa.CondicaoDoPublico))
            .Concat(DasBancas(configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas.Select(static banca => banca.Chave)), configuracao.Cronograma.ConferenciasDasBancas))
            .Concat(DasBancas(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas.Select(static banca => banca.Chave)), configuracao.Avaliacao.ConferenciasDasBancas))
            .Concat(configuracao.Coleta.Campos.SelectMany(static campo => campo.Condicoes))
            .Concat(configuracao.Coleta.GruposColetados.SelectMany(static grupo => grupo.Condicoes)));

    private static IEnumerable<CondicaoDnf> DasBancas(IEnumerable<ChaveLocal> chaves, ConferenciasDasBancasPorChave conferencias) =>
        chaves.SelectMany(chave => conferencias.Buscar(chave)?.Itens ?? []).SelectMany(static item => Condicoes(item.Predicado));

    private static IEnumerable<CondicaoDnf> Condicoes(PredicadoDnf? predicado) =>
        predicado?.Clausulas.SelectMany(static clausula => clausula.Condicoes) ?? [];
}
