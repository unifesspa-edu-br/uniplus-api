namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ProtecaoDasDeclaracoesHistoricasTests
{
    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void DaVersao_EnvelopeHistorico_SoProtegeDeclaracoesDasFasesIniciadas(string processo)
    {
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaEmProducaoDeTeste.Ler(processo);
        FaseCronograma[] fases = [.. configuracao.Cronograma.CronogramaFases];
        DateTimeOffset instante = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        FasesIniciadas iniciadas = new(fases.Take(1).Select(static f => KeyValuePair.Create(f.TipoFaseOrigemId, f.UnidadeResponsavel?.OrigemId)));
        AndamentoDasFases andamento = new(fases, configuracao.Avaliacao.Etapas, new DadosDaExecucao { Instante = instante, FasesIniciadas = iniciadas, ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() });
        DeclaracoesMantidasAusentes ausencias = DeclaracoesMantidasAusentes.DaVersao(configuracao.Cronograma, configuracao.Avaliacao, andamento);

        ConferirFases(fases, iniciadas, ausencias);
        ConferirEtapas(configuracao, fases, iniciadas, ausencias);
    }

    private static void ConferirFases(FaseCronograma[] fases, FasesIniciadas iniciadas, DeclaracoesMantidasAusentes ausencias)
    {
        foreach (FaseCronograma fase in fases)
            foreach (BancaRequerida banca in fase.BancasRequeridas)
                ausencias.ModalidadesDaBancaDaFase(fase.Chave, banca.Chave).Should().Be(iniciadas.Contem(fase.TipoFaseOrigemId));
    }

    private static void ConferirEtapas(ConfiguracaoPublicada configuracao, FaseCronograma[] fases, FasesIniciadas iniciadas, DeclaracoesMantidasAusentes ausencias)
    {
        foreach (EtapaProcesso etapa in configuracao.Avaliacao.Etapas)
        {
            bool protegida = fases.Any(f => f.Codigo == etapa.FaseCodigo && iniciadas.Contem(f.TipoFaseOrigemId));
            ausencias.CondicaoDaEtapa(etapa.Chave).Should().Be(protegida);
            foreach (BancaDaEtapa banca in etapa.Bancas)
                ausencias.ModalidadesDaBancaDaEtapa(etapa.Chave, banca.Chave).Should().Be(protegida);
        }
    }
}
