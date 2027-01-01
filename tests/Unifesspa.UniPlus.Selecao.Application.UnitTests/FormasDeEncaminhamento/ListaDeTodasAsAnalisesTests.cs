namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A lista mostra toda análise com banca da fase e das etapas, e diz o que a unidade pode fazer em cada uma.</summary>
public sealed class ListaDeTodasAsAnalisesTests
{
    private static readonly string[] Modalidades = ["LI_PPI", "LI_EP"];

    [Fact(DisplayName = "A importação das notas do ENEM aparece sem modo e não aceita outra banca; a análise ao lado aceita")]
    public async Task ImportacaoDasNotas_SemModoENaoAceitaOutraBanca()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
            .ComBancaNaFase("importacao", TipoDeBanca.ImportacaoDasNotasDoInep, null));

        (await cenario.Listar()).Value!.Analises
            .Select(static analise => (analise.Tipo.Codigo, TemModo: analise.FormaDeEncaminhamento is not null, analise.AceitaOutraBanca))
            .Should().Equal(("BANCA_ANALISE_DOCUMENTAL", true, true), ("BANCA_IMPORTACAO_NOTAS_INEP", false, false));
    }

    [Fact(DisplayName = "A análise de 2ª instância da fase e da etapa não aceita outra banca; a de 1ª instância aceita")]
    public async Task SegundaInstancia_NaoAceitaOutraBanca()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("segunda", TipoDeBanca.AnaliseDeRecursosDeSegundaInstancia, Modalidades)
            .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDeRecursos, Modalidades)
            .ComEtapa(1, TipoDeBanca.AnaliseDeRecursosDeSegundaInstancia, Modalidades, ["segunda_da_etapa"]);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        IReadOnlyList<AnaliseComBancasDto> analises = (await cenario.Listar()).Value!.Analises;

        analises.Select(static analise => (Tipo: analise.Tipo.Codigo, NaEtapa: analise.EtapaId is not null, analise.AceitaOutraBanca))
            .Should().Equal(
                ("BANCA_ANALISE_RECURSOS", false, true),
                ("BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA", false, false),
                ("BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA", true, false));
    }

    [Fact(DisplayName = "As análises da fase e da etapa sem chamadas aparecem com as bancas e sem modo, mesmo havendo uma definição gravada")]
    public async Task EtapaSemChamadas_ApareceSemModo()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste(organizadaEmChamadas: false)
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Definir(bancas.DaEtapa("hetero"), FormaDeEncaminhamento.Automatica);

        IReadOnlyList<AnaliseComBancasDto> analises = (await cenario.Listar()).Value!.Analises;

        analises.Select(static analise => (analise.BancaDeclaradaId, analise.EtapaId, Bancas: analise.Bancas.Count, analise.FormaDeEncaminhamento))
            .Should().Equal((bancas.DaFase("documental"), null, 1, null), (bancas.DaEtapa("hetero"), bancas.EtapaDa("hetero"), 1, null));
    }

    [Theory(DisplayName = "A análise que não recebe pessoas convocadas aparece na lista e continua sem indicação e sem modo de distribuição")]
    [InlineData(false, TipoDeBanca.AnaliseDocumental)]
    [InlineData(true, TipoDeBanca.AnaliseDeRecursos)]
    public async Task SemConvocados_NaoRecebeIndicacaoNemModo(bool organizadaEmChamadas, TipoDeBanca tipo)
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste(organizadaEmChamadas).ComBancaNaFase("banca", tipo, Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Responder(PermissaoSelecao.BancasIndicar, ResultadoDoAcesso.Permitido);

        AcessoAFaseNaIndicacao indicacao = await AcessoAIndicacaoDeBanca.DecidirNaFaseAsync(
            cenario.Acesso, new(cenario.Analises), (cenario.ProcessoId, cenario.FaseId), CancellationToken.None);
        Result<FormaDeEncaminhamentoLidaDto> definicao = await cenario.Definir(
            bancas.DaFase("banca"), FormaDeEncaminhamento.Automatica, DefinicaoDaFormaDeEncaminhamentoTests.Lida(0));

        (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which.FormaDeEncaminhamento.Should().BeNull();
        indicacao.Fase!.UnidadesDasAnalises.Should().BeEmpty();
        definicao.IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "Só a análise cuja banca recebe as pessoas em sessão tem entrevista, com ou sem chamadas")]
    public async Task TemEntrevista_SoComSessao()
    {
        foreach (bool organizadaEmChamadas in new[] { true, false })
        {
            CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste(organizadaEmChamadas)
                .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
                .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"])
                .ComSessao("hetero"));

            (await cenario.Listar()).Value!.Analises.Select(static analise => analise.TemEntrevista).Should().Equal(false, true);
        }
    }
}
