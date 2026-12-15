namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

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

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

public sealed class MinimoESobreposicaoComLeituraParcialTests
{
    private const string Item = "cronograma_tipo_de_banca_com_o_minimo_de_bancas";
    private static readonly CorretoresDasEtapas NenhumLido = new(new Dictionary<ReferenciaRegra, CorretoresDaRegra>());

    private static BancaRequerida Banca(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: true), [], BancasDeTeste.Regra());

    private static ConferenciaDaBancaDeclarada Filtro(BancaRequerida banca, params string[] codigos) =>
        new(banca.Chave, [.. codigos.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()))], []);

    private static CronogramaDoProcesso Cronograma(string parteRecusada, BancaRequerida primeira, BancaRequerida segunda) =>
        CronogramaDoProcesso.Do([new ModeloDeFase("AVALIACAO", 1) { Bancas = [primeira, segunda] }.Adotada()], ComPartesRecusadas(parteRecusada));

    private static EtapasDoProcesso EtapaComBancaUnica() => Etapas(EtapaNaFase("AVALIACAO") with
    {
        Bancas = [BancaDaEtapa.Criar(ChaveLocal.Criar("etapa_banca").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: true), BancasDeTeste.Regra())],
    });

    private static bool ItemAprovado(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        ConferenciaDasBancas.Itens(OrigemCandidatos.InscricaoPropria, cronograma, etapas, NenhumLido).Single(static item => item.Codigo == Item).Ok;

    [Fact]
    public void BancaDescartada_PainelPendente_SobreposicaoEOutroMinimoContinuamRecusados()
    {
        BancaRequerida primeira = Banca("primeira");
        BancaRequerida segunda = Banca("segunda");
        CronogramaDoProcesso cronograma = Cronograma("fases[0].bancasRequeridas", primeira, segunda);
        EtapasDoProcesso etapas = EtapaComBancaUnica();
        ConferenciasDasBancasPorChave filtros = new([Filtro(primeira, "AC", "PCD"), Filtro(segunda, "PCD")]);
        ItemAprovado(cronograma, Etapas()).Should().BeFalse();
        ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(cronograma, etapas, filtros).Select(static e => (e.Field, e.Error.Code))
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
        ConferenciasDasBancasPorChave filtros = new([Filtro(primeira, "AC"), Filtro(segunda, "PCD")]);
        ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(cronograma, Etapas(), filtros).Select(static e => (e.Field, e.Error.Code))
            .Should().Equal(("fases[0].bancasRequeridas[0]", "Banca.TipoExigeMaisDeUmaBanca"),
                ("fases[0].bancasRequeridas[1]", "Banca.TipoExigeMaisDeUmaBanca"));
    }
}
