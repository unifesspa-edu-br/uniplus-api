namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AnaliseComBancasTests
{
    private static readonly string[] SemRenda = ["LI_PPI", "LI_EP"];
    private static readonly string[] ComRenda = ["LB_PPI", "LB_EP"];

    [Fact(DisplayName = "Bancas paralelas fazem uma só análise, identificada pela primeira na ordem do edital")]
    public void BancasParalelas_UmaAnalise()
    {
        ConfiguracaoComBancasDeTeste configuracao = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDocumental, SemRenda)
            .ComBancaNaFase("segunda", TipoDeBanca.AnaliseDocumental, ["LI_EP", "LI_PPI"]);

        AnaliseComBancas analise = configuracao.Analises().Should().ContainSingle().Which;

        analise.PrimeiraBancaId.Should().Be(configuracao.DaFase("primeira"));
        analise.Bancas.Select(static banca => banca.Id).Should().Equal(configuracao.DaFase("primeira"), configuracao.DaFase("segunda"));
        analise.Modalidades.Should().Equal(SemRenda);
        analise.Tipo.Codigo.Should().Be(TipoDeBanca.AnaliseDocumental);
        analise.EtapaId.Should().BeNull();
    }

    [Fact(DisplayName = "A documental de quem comprova renda e a de quem não comprova são duas análises, mesmo com as bancas alternadas no edital")]
    public void ModalidadesDiferentes_DuasAnalises()
    {
        ConfiguracaoComBancasDeTeste configuracao = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("renda_a", TipoDeBanca.AnaliseDocumental, ComRenda)
            .ComBancaNaFase("sem_renda", TipoDeBanca.AnaliseDocumental, SemRenda)
            .ComBancaNaFase("renda_b", TipoDeBanca.AnaliseDocumental, ComRenda);

        configuracao.Analises().Select(static analise => analise.Bancas.Select(static banca => banca.Id)).Should().BeEquivalentTo(
            new[] { new[] { configuracao.DaFase("renda_a"), configuracao.DaFase("renda_b") }, [configuracao.DaFase("sem_renda")] });
    }

    [Fact(DisplayName = "Categorias de documento diferentes separam as análises")]
    public void CategoriasDiferentes_DuasAnalises()
    {
        ConfiguracaoComBancasDeTeste configuracao = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("renda", TipoDeBanca.AnaliseDocumental, ComRenda, "RENDA")
            .ComBancaNaFase("identidade", TipoDeBanca.AnaliseDocumental, ComRenda, "IDENTIDADE");

        IReadOnlyList<AnaliseComBancas> analises = configuracao.Analises();

        analises.Select(static analise => analise.PrimeiraBancaId).Should().Equal(configuracao.DaFase("renda"), configuracao.DaFase("identidade"));
        analises.Select(static analise => analise.Categorias.Single()).Should().Equal("RENDA", "IDENTIDADE");
    }

    [Fact(DisplayName = "Tipos de banca diferentes separam as análises")]
    public void TiposDiferentes_DuasAnalises() =>
        new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, ComRenda)
            .ComBancaNaFase("hetero", TipoDeBanca.Heteroidentificacao, ComRenda)
            .Analises().Should().HaveCount(2);

    [Fact(DisplayName = "A banca que não declara modalidades não se junta a nenhuma outra")]
    public void ModalidadesNaoDeclaradas_CadaBancaSozinha() =>
        new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDocumental, modalidades: null)
            .ComBancaNaFase("segunda", TipoDeBanca.AnaliseDocumental, modalidades: null)
            .Analises().Should().HaveCount(2).And.OnlyContain(static analise => analise.Modalidades.Count == 0);

    [Fact(DisplayName = "A fase vem antes das etapas dela, que seguem a ordem do edital; a etapa de outra fase não entra")]
    public void Etapas_DepoisDaFaseENaOrdem()
    {
        ConfiguracaoComBancasDeTeste configuracao = new ConfiguracaoComBancasDeTeste()
            .ComEtapa(2, TipoDeBanca.AvaliacaoBiopsicossocial, ["LI_PCD"], ["biopsicossocial"])
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, ["LI_PPI"], ["hetero_a", "hetero_b"])
            .ComEtapa(3, TipoDeBanca.Heteroidentificacao, ["LI_PPI"], ["alheia"], codigoDaFase: "OUTRA_FASE")
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, ComRenda);

        IReadOnlyList<AnaliseComBancas> analises = configuracao.Analises();

        analises.Select(static analise => analise.PrimeiraBancaId).Should().Equal(
            configuracao.DaFase("documental"), configuracao.DaEtapa("hetero_a"), configuracao.DaEtapa("biopsicossocial"));
        analises.Select(static analise => analise.EtapaId is null).Should().Equal(true, false, false);
        analises[1].Bancas.Should().HaveCount(2);
    }

    [Theory(DisplayName = "Uma só banca que recebe convocados já aceita a forma; as de recurso e de importação não aceitam")]
    [InlineData(PapelDaBanca.AvaliaOMerito, true)]
    [InlineData(PapelDaBanca.ConfereEPedeReenvio, true)]
    [InlineData(PapelDaBanca.JulgaAPrimeiraInstancia, false)]
    [InlineData(PapelDaBanca.JulgaASegundaInstancia, false)]
    [InlineData(PapelDaBanca.ImportaAsNotasDoInep, false)]
    [InlineData(PapelDaBanca.ImportaCandidatos, false)]
    public void FaseEmChamadas_OPapelDizSeAceita(PapelDaBanca papel, bool aceita) =>
        new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("banca", TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, papel), ComRenda)
            .Analises().Single().AceitaFormaDeEncaminhamento.Should().Be(aceita);

    [Theory(DisplayName = "Só a importação das notas do INEP e a 2ª instância com banca aberta recusam cadastrar outra banca")]
    [InlineData(PapelDaBanca.AvaliaOMerito, false)]
    [InlineData(PapelDaBanca.JulgaAPrimeiraInstancia, false)]
    [InlineData(PapelDaBanca.ImportaAsNotasDoInep, true)]
    [InlineData(PapelDaBanca.ImportaCandidatos, false)]
    [InlineData(PapelDaBanca.JulgaASegundaInstancia, true)]
    [InlineData(PapelDaBanca.ConfereEPedeReenvio, false)]
    public void RecusasDeOutraBanca_PapelDizSeRecusa(PapelDaBanca papel, bool recusa)
    {
        AnaliseComBancas analise = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("banca", TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, papel), ComRenda)
            .Analises().Single();

        analise.RecusasDeOutraBanca(static _ => false).Count.Should().Be(recusa ? 1 : 0);
    }

    [Fact(DisplayName = "A 2ª instância com a banca do edital encerrada não recusa cadastrar outra banca")]
    public void SegundaInstanciaComBancaEncerrada_NaoRecusa()
    {
        AnaliseComBancas analise = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("banca", TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.JulgaASegundaInstancia), ComRenda)
            .Analises().Single();

        analise.RecusasDeOutraBanca(static _ => true).Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase que não é organizada em chamadas não aceita a forma")]
    public void FaseSemChamadas_NaoAceita() =>
        new ConfiguracaoComBancasDeTeste(organizadaEmChamadas: false)
            .ComBancaNaFase("homologacao", TipoDeBanca.HomologacaoDasInscricoes, ComRenda)
            .Analises().Single().AceitaFormaDeEncaminhamento.Should().BeFalse();

    [Fact(DisplayName = "Do mesmo tipo, a banca que não recebe convocados não se junta à que recebe")]
    public void MesmoTipoComPapeisDiferentes_SoUmaAceita()
    {
        TipoDeBancaCopiado importa = TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.ImportaCandidatos);

        new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("importa", importa, ComRenda)
            .ComBancaNaFase("avalia", TipoDeBanca.AnaliseDocumental, ComRenda)
            .Analises().Select(static analise => analise.AceitaFormaDeEncaminhamento).Should().Equal(false, true);
    }

    [Fact(DisplayName = "A primeira banca que atende a modalidade da pessoa é sempre a que identifica uma análise")]
    public void PrimeiraBancaDeCadaModalidade_IdentificaUmaAnalise()
    {
        BancaDaAnalise[] bancas = [Banca("LB_PPI", "LI_PPI"), Banca("LI_PPI"), Banca("LI_PPI", "LB_PPI"), Banca("LI_EP", "LI_PPI")];
        FaseCronograma fase = FaseOrganizadaEmChamadasDeTeste.Criar(1, "HABILITACAO", "fase");

        IReadOnlyList<AnaliseComBancas> analises = AnaliseComBancas.DoLugar(fase, null, bancas);

        string[] modalidades = ["LB_PPI", "LI_PPI", "LI_EP"];
        analises.Select(static analise => analise.PrimeiraBancaId).Should()
            .Contain(modalidades.Select(modalidade => bancas.First(banca => banca.Modalidades.Atende(modalidade)).Id));
        analises.Select(static analise => analise.Bancas.Count).Should().Equal(2, 1, 1);
    }

    private static BancaDaAnalise Banca(params string[] modalidades) => new(
        Guid.CreateVersion7(), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Heteroidentificacao), [], new FiltroDeModalidades(true, modalidades), null);
}
