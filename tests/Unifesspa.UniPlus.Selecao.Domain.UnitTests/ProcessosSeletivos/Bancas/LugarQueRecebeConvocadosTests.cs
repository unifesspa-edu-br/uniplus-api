namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.BancasDaChamadaDeTeste;

public sealed class LugarQueRecebeConvocadosTests
{
    [Theory(DisplayName = "Só a banca que avalia o mérito e a que confere e pede reenvio recebem convocados")]
    [InlineData(PapelDaBanca.AvaliaOMerito, true)]
    [InlineData(PapelDaBanca.ConfereEPedeReenvio, true)]
    [InlineData(PapelDaBanca.JulgaAPrimeiraInstancia, false)]
    [InlineData(PapelDaBanca.JulgaASegundaInstancia, false)]
    [InlineData(PapelDaBanca.ImportaAsNotasDoInep, false)]
    [InlineData(PapelDaBanca.ImportaCandidatos, false)]
    public void PapelDaBanca_DizSeRecebeConvocados(PapelDaBanca papel, bool recebe) =>
        Lugares(Fase(), [Etapa(1, null, Banca("banca", TipoDeBanca.AnaliseDocumental, papel))]).Should().HaveCount(recebe ? 1 : 0);

    [Fact(DisplayName = "A fase com banca vem antes das etapas dela, que seguem a ordem do edital; a etapa de outra fase não entra")]
    public void Lugares_FaseAntesDasEtapas()
    {
        BancaRequerida daFase = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, Chave("da_fase"));
        BancaDaEtapa primeira = Banca("primeira", TipoDeBanca.Entrevista);
        BancaDaEtapa segunda = Banca("segunda", TipoDeBanca.Entrevista);

        IReadOnlyList<LugarQueRecebeConvocados> lugares = Lugares(Fase(daFase),
            [Etapa(2, null, segunda), Etapa(1, null, primeira), EtapaDaFase("OUTRA_FASE", 3, null, Banca("alheia", TipoDeBanca.Entrevista))]);

        lugares.Select(static lugar => lugar.Analises.Single().PrimeiraBancaId).Should().Equal(daFase.Id, primeira.Id, segunda.Id);
    }

    [Fact(DisplayName = "No mesmo lugar, as bancas do mesmo tipo, das mesmas categorias e das mesmas modalidades fazem uma só análise, e a de recurso fica fora")]
    public void Lugar_ReuneAsBancasPeloTipoEPelasCategorias()
    {
        BancaRequerida[] bancas =
        [
            QueJulga("documental_a", "RENDA"),
            QueJulga("documental_b", "RENDA"),
            QueJulga("documental_c", "IDENTIDADE"),
            BancasDeTeste.DaFase(TipoDeBanca.Entrevista, Chave("entrevista")),
            BancasDeTeste.DaFase(TipoDeBanca.AnaliseDeRecursos, Chave("recursos")),
        ];

        Dictionary<string, string[]?> atende = bancas.ToDictionary(static banca => banca.Chave.Valor, static string[]? (_) => ["AC"]);

        Lugares(Fase(bancas), [], atende).Single().Analises.Select(static analise => analise.Bancas.Select(static banca => banca.Id).ToArray()).Should().BeEquivalentTo(
            new[] { new[] { bancas[0].Id, bancas[1].Id }, [bancas[2].Id], [bancas[3].Id] });
    }

    [Fact(DisplayName = "Sem condição do público, o lugar recebe todos os convocados")]
    public void SemCondicao_RecebeTodos() =>
        Lugares(Fase(), [Etapa(1, null, Banca("banca", TipoDeBanca.Entrevista))]).Single()
            .Recebe(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Verdadeiro);

    [Fact(DisplayName = "Bancas do mesmo tipo com modalidades diferentes fazem análises diferentes, e cada pessoa vai só à da modalidade dela")]
    public void DaModalidade_SeparaAsBancasPelasModalidades()
    {
        BancaDaEtapa ppi = Banca("ppi", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa ampla = Banca("ampla", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa outraDePpi = Banca("outra_de_ppi", TipoDeBanca.AnaliseDocumental);

        LugarQueRecebeConvocados lugar = LugarCom(Etapa(1, null, ppi, ampla, outraDePpi),
            new() { ["ppi"] = ["LB_PPI", "LI_PPI"], ["ampla"] = ["AC"], ["outra_de_ppi"] = ["LI_PPI", "LB_PPI"] });

        IdsDasBancas(lugar.DaModalidade("LI_PPI")).Should().Equal(ppi.Id, outraDePpi.Id);
        IdsDasBancas(lugar.DaModalidade("AC")).Should().Equal(ampla.Id);
        lugar.DaModalidade("AC").SemBanca.Should().BeEmpty();
        lugar.DaModalidade("LI_PPI").ComBanca.Single().PrimeiraBancaId.Should().Be(ppi.Id);
    }

    [Fact(DisplayName = "Quando nenhuma banca atende a modalidade, a análise aparece sem banca, uma vez só")]
    public void DaModalidade_NenhumaBancaAtende_FicaSemBanca()
    {
        LugarQueRecebeConvocados lugar = LugarCom(
            Etapa(1, null, Banca("ppi", TipoDeBanca.Heteroidentificacao), Banca("a", TipoDeBanca.Heteroidentificacao), Banca("b", TipoDeBanca.Heteroidentificacao)),
            new() { ["ppi"] = ["LB_PPI"], ["a"] = null, ["b"] = null });

        lugar.Analises.Should().HaveCount(3, "sem modalidades declaradas, uma banca não se junta a outra");
        AnalisesDaModalidade daPessoa = lugar.DaModalidade("AC");

        daPessoa.ComBanca.Should().BeEmpty();
        daPessoa.SemBanca.Should().ContainSingle().Which.Should().BeSameAs(lugar.Analises[0].Tipo);
    }

    [Fact(DisplayName = "Bancas do mesmo tipo com categorias de documento diferentes dão uma análise por grupo de categorias")]
    public void DaModalidade_CategoriasDiferentes_UmaAnalisePorGrupo()
    {
        BancaRequerida[] bancas = [QueJulga("renda", "RENDA"), QueJulga("identidade", "IDENTIDADE")];
        LugarQueRecebeConvocados lugar = Lugares(Fase(bancas), [], new() { ["renda"] = ["AC"], ["identidade"] = ["AC"] }).Single();

        lugar.DaModalidade("AC").ComBanca.Select(static analise => analise.PrimeiraBancaId).Should().Equal(bancas[0].Id, bancas[1].Id);
    }

    [Fact(DisplayName = "A banca que só importa candidatos, declarada antes, não identifica nem integra a análise da que avalia")]
    public void DaModalidade_ImportacaoDeclaradaAntes_FicaDeFora()
    {
        BancaDaEtapa importa = Banca("importa", TipoDeBanca.AnaliseDocumental, PapelDaBanca.ImportaCandidatos);
        BancaDaEtapa avalia = Banca("avalia", TipoDeBanca.AnaliseDocumental);

        LugarQueRecebeConvocados lugar = LugarCom(Etapa(1, null, importa, avalia), new() { ["importa"] = ["AC"], ["avalia"] = ["AC"] });

        lugar.Analises.Should().ContainSingle().Which.PrimeiraBancaId.Should().Be(avalia.Id);
        IdsDasBancas(lugar.DaModalidade("AC")).Should().Equal(avalia.Id);
    }

    [Fact(DisplayName = "A banca leva a composição que o edital exige dela")]
    public void Banca_LevaAComposicaoDeclarada() =>
        Lugar(Fase(), Etapa(1, null, Banca("banca", TipoDeBanca.Entrevista))).Analises.Single().Bancas.Single().Composicao!
            .Should().Match<ComposicaoDeclarada>(static composicao => composicao.MinimoDeTitulares == 3 && composicao.ExigePresidencia);

    [Fact(DisplayName = "A análise que decide espera todos os formulários obrigatórios da fase; o facultativo e o de outra fase não contam")]
    public void EnvioConcluido_BancaQueDecide_TodosOsObrigatoriosDaFase()
    {
        FaseCronograma fase = Fase();
        LugarQueRecebeConvocados lugar = Lugar(fase, Etapa(1, null, Banca("banca", TipoDeBanca.Entrevista)),
            Formulario("DADOS", fase), Formulario("DOCUMENTOS", fase), Formulario("EXTRA", fase, obrigatorio: false), Formulario("OUTRO", Fase()));

        lugar.EnvioConcluido(Enviados("DADOS", "EXTRA")).Should().BeFalse();
        lugar.EnvioConcluido(Enviados("DADOS", "DOCUMENTOS")).Should().BeTrue();
    }

    [Fact(DisplayName = "A pré-análise também espera todos os formulários obrigatórios da fase, e não só os que ela confere")]
    public void EnvioConcluido_PreAnalise_TodosOsObrigatoriosDaFase()
    {
        FaseCronograma fase = Fase();
        LugarQueRecebeConvocados lugar = Lugar(fase, BancasDaChamadaDeTeste.PreAnalise(1, new(null, "produtora", null), Banca("banca", TipoDeBanca.AnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio)),
            Formulario("CONFERIDO", fase, produtora: "produtora"), Formulario("OUTRO", fase));

        lugar.EnvioConcluido(Enviados("CONFERIDO")).Should().BeFalse();
        lugar.EnvioConcluido(Enviados("CONFERIDO", "OUTRO")).Should().BeTrue();
    }

    private static IEnumerable<Guid> IdsDasBancas(AnalisesDaModalidade analises) =>
        analises.ComBanca.Single().Bancas.Select(static banca => banca.Id);

    private static LugarQueRecebeConvocados LugarCom(EtapaProcesso etapa, Dictionary<string, string[]?> atende) =>
        Lugares(Fase(), [etapa], atende).Single();

    private static LugarQueRecebeConvocados Lugar(FaseCronograma fase, EtapaProcesso etapa, params FormularioProcesso[] formularios) =>
        LugarQueRecebeConvocados.Da(fase, Configuracao(
            fase, [etapa], new Dictionary<string, string[]?>(), VersoesPublicadasDeTeste.Versao(formularios, []))).Single();

    private static FormularioProcesso Formulario(string codigo, FaseCronograma fase, bool obrigatorio = true, string? produtora = null)
    {
        FormularioProcesso formulario = FormularioProcesso.Proposto(
            obrigatorio ? ColetaDeTeste.Obrigatorio(codigo, fase) : ColetaDeTeste.Facultativo(codigo, fase), []);
        formulario.DeclararEtapaProdutora(produtora);
        return formulario;
    }

    private static HashSet<CodigoDoFormulario> Enviados(params string[] codigos) =>
        [.. codigos.Select(static codigo => CodigoDoFormulario.Criar(codigo).Value!)];

    private static BancaRequerida QueJulga(string chave, string categoria) =>
        BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, Chave(chave), exige: false, [CategoriaJulgada.Criar(Guid.CreateVersion7(), categoria, categoria)]);

    private static IReadOnlyList<LugarQueRecebeConvocados> Lugares(
        FaseCronograma fase, EtapaProcesso[] etapas, Dictionary<string, string[]?>? atende = null) =>
        LugarQueRecebeConvocados.Da(fase, Configuracao(fase, etapas, atende ?? []));
}
