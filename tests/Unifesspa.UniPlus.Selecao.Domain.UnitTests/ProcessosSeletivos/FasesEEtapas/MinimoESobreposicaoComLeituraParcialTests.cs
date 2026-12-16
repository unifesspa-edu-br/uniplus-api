namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.ApoioDoMinimoDeBancas;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

public sealed class MinimoESobreposicaoComLeituraParcialTests
{
    private static BancaRequerida Banca(string chave) =>
        BancasDeTeste.DaFase(TipoDeBanca.Heteroidentificacao, ChaveLocal.Criar(chave).Value, true, []);

    private static CronogramaDoProcesso Cronograma(string parteRecusada, BancaRequerida primeira, BancaRequerida segunda) =>
        CronogramaDoProcesso.Do([new ModeloDeFase("AVALIACAO", 1) { Bancas = [primeira, segunda] }.Adotada()], ComPartesRecusadas(parteRecusada));

    private static EtapasDoProcesso EtapaComBancaUnica() => Etapas(EtapaNaFase("AVALIACAO") with
    {
        Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao, ChaveLocal.Criar("etapa_banca").Value, true)],
    });

    [Fact]
    public void BancaUnica_SemModalidades_RecusaMinimoDoTipo()
    {
        ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(
                CronogramaDoProcesso.Do([], OrigemNoDocumento.Identidade), EtapaComBancaUnica())
            .Select(static erro => (erro.Field, erro.Error.Code))
            .Should().Equal(("etapas[0].bancas[0]", "Banca.TipoExigeMaisDeUmaBanca"));
    }

    [Fact]
    public void BancaDescartada_PainelPendente_SobreposicaoEOutroMinimoContinuamRecusados()
    {
        BancaRequerida primeira = Banca("primeira");
        BancaRequerida segunda = Banca("segunda");
        CronogramaDoProcesso cronograma = Cronograma("fases[0].bancasRequeridas", primeira, segunda);
        EtapasDoProcesso etapas = EtapaComBancaUnica();
        ConferenciasDasBancasPorChave filtros = new([Filtro(primeira.Chave, "AC", "PCD"), Filtro(segunda.Chave, "PCD")]);
        ItemAprovado(cronograma, Etapas()).Should().BeFalse();
        ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(cronograma, etapas, filtros, new([Filtro(ChaveLocal.Criar("etapa_banca").Value, "AC")])).Select(static e => (e.Field, e.Error.Code))
            .Should().Equal(("etapas[0].bancas[0]", "Banca.TipoExigeMaisDeUmaBanca"));
        ConferenciaDasCompetenciasDasBancas.Conferir(cronograma, etapas, filtros, new([new(ChaveLocal.Criar("etapa_banca").Value, null, [])]), ["AC", "PCD", "OUTRA"])
            .Select(static e => (e.Field, e.Error.Code)).Should().Equal(("fases[0].bancasRequeridas[1].modalidadesDaConvocacao", BancaErrorCodes.CompetenciasSobrepostas));
    }

    [Fact]
    public void FalhaDeLeituraDaUnidade_NaoSuspendeMinimoPorCompetencia()
    {
        BancaRequerida primeira = Banca("primeira");
        BancaRequerida segunda = Banca("segunda");
        CronogramaDoProcesso cronograma = Cronograma("fases[0].unidadeResponsavel", primeira, segunda);
        ConferenciasDasBancasPorChave filtros = new([Filtro(primeira.Chave, "AC"), Filtro(segunda.Chave, "PCD")]);
        ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(cronograma, Etapas(), filtros).Select(static e => (e.Field, e.Error.Code))
            .Should().Equal(("fases[0].bancasRequeridas[0]", "Banca.TipoExigeMaisDeUmaBanca"),
                ("fases[0].bancasRequeridas[1]", "Banca.TipoExigeMaisDeUmaBanca"));
    }
}
