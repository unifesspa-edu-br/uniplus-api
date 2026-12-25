namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que a lista das análises mostra, só para leitura, das regras do edital; a fase é do CEPS e uma etapa é da CGA.</summary>
public sealed class RegrasDoEditalNasAnalisesTests
{
    private static readonly string[] Modalidades = ["LI_PPI", "LI_EP"];
    private static readonly UnidadeResponsavelSnapshot DaEtapa = UnidadesDeTeste.Cga;

    [Fact(DisplayName = "A regra de recurso da fase aparece nas análises da unidade da fase, inclusive a da etapa sem unidade própria")]
    public async Task RecursoDaFase_SoNasAnalisesDaUnidadeDaFase()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(ComFaseEDuasEtapas().ComRecursoNaFase(ParametrosDoRecursoDeTeste.Declarados(valor: 2m)));

        IReadOnlyList<AnaliseComBancasDto> analises = await ListarAsync(cenario);

        analises.Select(static analise => analise.RegraDeRecursoDaFase?.PrazoValor).Should().Equal(2m, null, 2m);
    }

    [Fact(DisplayName = "Quem só cuida das bancas da etapa não recebe a regra de recurso da fase")]
    public async Task RecursoDaFase_QuemSoCuidaDaEtapa_Nula()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(ComFaseEDuasEtapas().ComRecursoNaFase(ParametrosDoRecursoDeTeste.Declarados()));
        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar);

        (await ListarAsync(cenario)).Should().ContainSingle().Which.RegraDeRecursoDaFase.Should().BeNull();
    }

    [Fact(DisplayName = "Na fase que não admite recurso, a regra de recurso da fase vem nula")]
    public async Task RecursoDaFase_FaseSemRecurso_Nula() =>
        (await ListarAsync(new(ComFaseEDuasEtapas()))).Should().OnlyContain(static analise => analise.RegraDeRecursoDaFase == null);

    [Fact(DisplayName = "As regras de recurso da etapa vêm na ordem da etapa, cada uma com o ato; sem recurso e na fase, a lista é vazia")]
    public async Task RecursosDaEtapa_NaOrdemDaEtapa()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(ComDoisRecursosNaEtapaDaCga());

        IReadOnlyList<AnaliseComBancasDto> analises = await ListarAsync(cenario);

        analises.Select(static analise => analise.RegrasDeRecursoDaEtapa.Count).Should().Equal(0, 2, 0);
        analises[1].RegrasDeRecursoDaEtapa.Select(static regra => (regra.AtoCodigo, regra.Parametros.PrazoValor))
            .Should().Equal(("GABARITO", 1m), ("RESULTADO_DA_PROVA", 3m));
    }

    [Fact(DisplayName = "Quem só cuida das bancas da etapa recebe as regras de recurso dela")]
    public async Task RecursosDaEtapa_QuemSoCuidaDaEtapa_Recebe()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(ComDoisRecursosNaEtapaDaCga());
        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar);

        (await ListarAsync(cenario)).Should().ContainSingle().Which.RegrasDeRecursoDaEtapa.Should().HaveCount(2);
    }

    [Fact(DisplayName = "As modalidades atendidas vêm com o nome do edital, na ordem das modalidades")]
    public async Task ModalidadesAtendidas_ComONomeDoEdital()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(ComBancaDocumental(Modalidades).ComModalidadesOfertadas("LI_EP", "LI_PPI"));

        AnaliseComBancasDto analise = (await ListarAsync(cenario)).Single();

        analise.ModalidadesAtendidas.Should().Equal(analise.Modalidades.Select(
            static codigo => new ModalidadeNaAnaliseDto(codigo, ModalidadesNoCadastroDeTeste.NomeDe(codigo))));
    }

    [Fact(DisplayName = "Sem modalidades declaradas, não há modalidade atendida nem se diz que a análise atende todas")]
    public async Task ModalidadesAtendidas_SemDeclaracao_Vazia()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(ComBancaDocumental(null).ComModalidadesOfertadas("LI_PPI"));

        AnaliseComBancasDto analise = (await ListarAsync(cenario)).Single();

        analise.ModalidadesAtendidas.Should().BeEmpty();
        analise.AtendeTodasAsModalidades.Should().BeFalse();
    }

    [Theory(DisplayName = "A análise atende todas as modalidades quando declara cada uma das ofertadas no processo")]
    [InlineData("LI_PPI,LI_EP", true)]
    [InlineData("LI_PPI,LI_EP,LI_Q", false)]
    [InlineData("", false)]
    public async Task AtendeTodasAsModalidades_ConformeAOferta(string oferecidas, bool esperado)
    {
        ArgumentNullException.ThrowIfNull(oferecidas);
        CenarioDaFormaDeEncaminhamento cenario = new(ComBancaDocumental(Modalidades)
            .ComModalidadesOfertadas(oferecidas.Split(',', StringSplitOptions.RemoveEmptyEntries)));

        (await ListarAsync(cenario)).Single().AtendeTodasAsModalidades.Should().Be(esperado);
    }

    [Theory(DisplayName = "A análise diz se a fase é organizada em chamadas")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FaseOrganizadaEmChamadas_ComoAFase(bool organizadaEmChamadas)
    {
        CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste(organizadaEmChamadas)
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades));

        (await ListarAsync(cenario)).Single().FaseOrganizadaEmChamadas.Should().Be(organizadaEmChamadas);
    }

    [Fact(DisplayName = "A análise da fase traz os códigos das categorias das bancas dela; a da etapa não tem categoria")]
    public async Task Categorias_DaFaseEDaEtapa()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades, "RENDA", "ETNIA")
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]));

        IReadOnlyList<AnaliseComBancasDto> analises = await ListarAsync(cenario);

        analises[0].Categorias.Should().Equal("ETNIA", "RENDA");
        analises[1].Categorias.Should().BeEmpty();
    }

    private static async Task<IReadOnlyList<AnaliseComBancasDto>> ListarAsync(CenarioDaFormaDeEncaminhamento cenario) =>
        (await cenario.Listar()).Value!.Analises;

    private static ConfiguracaoComBancasDeTeste ComBancaDocumental(string[]? modalidades) =>
        new ConfiguracaoComBancasDeTeste().ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, modalidades);

    // Na ordem da lista: a análise da fase, a da etapa que a CGA cuida e a da etapa sem unidade própria.
    private static ConfiguracaoComBancasDeTeste ComFaseEDuasEtapas() => ComBancaDocumental(Modalidades)
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"])
        .ComEtapa(2, TipoDeBanca.Entrevista, Modalidades, ["entrevista"])
        .ComUnidadeDasBancas("hetero", DaEtapa);

    private static ConfiguracaoComBancasDeTeste ComDoisRecursosNaEtapaDaCga() => ComFaseEDuasEtapas().ComRecursosNaEtapa("hetero",
        ("RESULTADO_DA_PROVA", ParametrosDoRecursoDeTeste.Declarados(valor: 3m)), ("GABARITO", ParametrosDoRecursoDeTeste.Declarados(valor: 1m)));
}
