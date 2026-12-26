namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Projeta as bancas declaradas e as exigências do lugar em que são realizadas.</summary>
internal static class BancasParaConsequencias
{
    internal static IEnumerable<BancaComExigencias> Ler(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
    [
        .. Posicoes(configuracao, "fases", cronograma.Fases.Count).SelectMany(indice => DaFase(configuracao, cronograma.Fases[indice], indice)),
        .. Posicoes(configuracao, "etapas", etapas.Etapas.Count).SelectMany(indice => DaEtapa(configuracao, etapas.Etapas[indice], indice)),
    ];

    private static IEnumerable<BancaComExigencias> DaFase(ConfiguracaoDeclarada configuracao, FaseDeclarada fase, int indice)
    {
        return fase.Bancas.Declaradas.Select(banca => (banca, posicao: banca.Posicao))
            .OrderBy(par => configuracao.Origem.PosicaoDeOrigem($"fases[{indice}].bancasRequeridas", par.posicao))
            .Select(par => new BancaComExigencias(
                $"fases[{indice}].bancasRequeridas[{par.posicao}].consequenciaDaAusencia", $"{par.banca.Citacao} da fase {fase.Citacao}", par.banca.ConsequenciaDaAusencia,
                ExigenciasDoLugarDaBanca.DaFase(configuracao.Exigencias, fase.Id, par.banca.CandidatosAtendidos)));
    }

    private static IEnumerable<BancaComExigencias> DaEtapa(ConfiguracaoDeclarada configuracao, EtapaDeclarada etapa, int indice)
    {
        IReadOnlyList<DocumentoExigido> exigencias = ExigenciasDoLugarDaBanca.DaEtapa(configuracao.Exigencias, etapa.Id);
        return etapa.Bancas.Declaradas.Select(banca => (banca, posicao: banca.Posicao))
            .OrderBy(par => configuracao.Origem.PosicaoDeOrigem($"etapas[{indice}].bancas", par.posicao))
            .Select(par => new BancaComExigencias(
                $"etapas[{indice}].bancas[{par.posicao}].consequenciaDaAusencia", $"{par.banca.Citacao} da etapa {etapa.Nome}", par.banca.ConsequenciaDaAusencia, exigencias));
    }

    private static IEnumerable<int> Posicoes(ConfiguracaoDeclarada configuracao, string lista, int quantidade) =>
        Enumerable.Range(0, quantidade).OrderBy(indice => configuracao.Origem.PosicaoDeOrigem(lista, indice));

    internal sealed record BancaComExigencias(string Caminho, string Citacao, ConsequenciaDoDescumprimento? Consequencia, IReadOnlyList<DocumentoExigido> Exigencias);
}
