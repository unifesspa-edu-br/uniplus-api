namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConsultasDaFormaDeEncaminhamentoTests
{
    private const string Aviso =
        "A unidade ainda não definiu o modo de distribuição das pessoas entre as bancas desta análise. Enquanto não definir, vale o modo manual: a unidade indica a banca de cada pessoa.";

    private static readonly string[] Modalidades = ["LI_PPI", "LI_EP"];

    [Theory(DisplayName = "Sem definição, vale o modo manual com o aviso, seja qual for o tipo da banca")]
    [InlineData(TipoDeBanca.AnaliseDocumental)]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task SemDefinicao_ManualComAviso(TipoDeBanca tipo)
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste().ComBancaNaFase("primeira", tipo, Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        FormaDeEncaminhamentoDaAnaliseDto naLista = (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which.FormaDeEncaminhamento!;
        FormaDeEncaminhamentoLidaDto lida = (await cenario.Obter(bancas.DaFase("primeira"))).Value!;

        naLista.Should().Be(new FormaDeEncaminhamentoDaAnaliseDto(naLista.Forma, false, "\"0\"", Aviso));
        naLista.Forma.Codigo.Should().Be("MANUAL");
        lida.ETag.Should().Be("\"0\"");
        lida.Forma.Should().BeEquivalentTo(new { Forma = new { Codigo = "MANUAL", Rotulo = "Manual" }, Definida = false, Aviso });
        lida.Forma.Mudancas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A pré-análise, que confere e pede reenvio sem decidir, aparece na lista e tem o modo, mesmo com uma só banca")]
    public async Task PreAnalise_ComUmaSoBanca_ApareceETemOModo()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste().ComBancaNaFase(
            "pre_analise", TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio), Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        AnaliseComBancasDto analise = (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which;

        (analise.BancaDeclaradaId, analise.Tipo.Codigo, analise.FormaDeEncaminhamento!.Aviso)
            .Should().Be((bancas.DaFase("pre_analise"), "BANCA_PRE_ANALISE_DOCUMENTAL", Aviso));
        analise.Bancas.Should().ContainSingle();
        (await cenario.Obter(bancas.DaFase("pre_analise"))).Value!.Forma.Forma.Codigo.Should().Be("MANUAL");
    }

    [Fact(DisplayName = "A retificação que muda as modalidades e mantém a primeira banca mantém o modo definido")]
    public async Task Retificacao_MudaModalidades_MantemOModo()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDocumental, Modalidades);
        CenarioDaFormaDeEncaminhamento antes = new(bancas);
        antes.Definir(bancas.DaFase("primeira"), FormaDeEncaminhamento.Automatica);

        bancas.MudarModalidades("primeira", ["LB_PPI"]);
        CenarioDaFormaDeEncaminhamento depois = new(bancas, antes.ProcessoId);
        depois.Formas.Definicoes.AddRange(antes.Formas.Definicoes);

        AnaliseComBancasDto analise = (await depois.Listar()).Value!.Analises.Should().ContainSingle().Which;
        analise.Modalidades.Should().Equal("LB_PPI");
        (analise.FormaDeEncaminhamento!.Forma.Codigo, analise.FormaDeEncaminhamento!.Definida).Should().Be(("AUTOMATICA", true));
    }

    [Fact(DisplayName = "Retirada a primeira banca, a análise volta a ficar sem modo definido, com o aviso")]
    public async Task Retificacao_RetiraAPrimeiraBanca_VoltaASemDefinicao()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDocumental, Modalidades)
            .ComBancaNaFase("segunda", TipoDeBanca.AnaliseDocumental, Modalidades);
        CenarioDaFormaDeEncaminhamento antes = new(bancas);
        antes.Definir(bancas.DaFase("primeira"), FormaDeEncaminhamento.Automatica);

        bancas.RetirarDaFase("primeira");
        CenarioDaFormaDeEncaminhamento depois = new(bancas, antes.ProcessoId);
        depois.Formas.Definicoes.AddRange(antes.Formas.Definicoes);

        AnaliseComBancasDto analise = (await depois.Listar()).Value!.Analises.Should().ContainSingle().Which;
        analise.BancaDeclaradaId.Should().Be(bancas.DaFase("segunda"));
        (analise.FormaDeEncaminhamento!.Forma.Codigo, analise.FormaDeEncaminhamento!.Definida, analise.FormaDeEncaminhamento!.Aviso)
            .Should().Be(("MANUAL", false, Aviso));
    }

    [Fact(DisplayName = "A lista traz as análises da fase e das etapas, com as bancas numeradas e o modo de cada uma")]
    public async Task Listar_FaseEEtapa_ComBancasNumeradas()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDaEtapa();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Definir(bancas.DaFase("primeira"), FormaDeEncaminhamento.Automatica);

        AnalisesComBancasDto lista = (await cenario.Listar()).Value!;

        lista.Analises.Should().OnlyContain(static analise => analise.PodeAlterar);
        lista.Analises.Select(static analise => (analise.BancaDeclaradaId, analise.EtapaId, analise.Tipo.Codigo)).Should().Equal(
            (bancas.DaFase("primeira"), null, "BANCA_ANALISE_DOCUMENTAL"),
            (bancas.DaEtapa("hetero"), bancas.EtapaDa("hetero"), "BANCA_HETEROIDENTIFICACAO"));
        lista.Analises[0].Bancas.Select(static banca => (banca.BancaId, banca.Numero, banca.ProntaParaReceber))
            .Should().Equal((bancas.DaFase("primeira"), 1, false), (bancas.DaFase("segunda"), 2, false));
        lista.Analises[0].Modalidades.Should().Equal(Modalidades);
        lista.Analises.Select(static analise => (analise.FormaDeEncaminhamento!.Forma.Codigo, analise.FormaDeEncaminhamento!.Etag, analise.FormaDeEncaminhamento!.Aviso))
            .Should().Equal(("AUTOMATICA", "\"1\"", null), ("MANUAL", "\"0\"", Aviso));
    }

    [Fact(DisplayName = "Duas etapas com o mesmo tipo de banca se distinguem pelo nome da etapa; a análise da própria fase não tem etapa")]
    public async Task Listar_TipoRepetidoEntreEtapas_TrazOsNomesDoLugar()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDaEtapa().ComEtapa(2, TipoDeBanca.Heteroidentificacao, Modalidades, ["outra_hetero"]));

        AnalisesComBancasDto lista = (await cenario.Listar()).Value!;

        lista.Analises.Select(static analise => (analise.NomeDaFase, analise.NomeDaEtapa))
            .Should().Equal(("Habilitação", null), ("Habilitação", "Etapa 1"), ("Habilitação", "Etapa 2"));
        lista.Analises.Skip(1).Select(static analise => analise.Rotulo).Distinct().Should().ContainSingle();
    }

    [Fact(DisplayName = "A lista diz quais bancas da fase e da etapa já têm a composição que o edital exige")]
    public async Task Listar_DizQuaisBancasEstaoProntas()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDaEtapa();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Completar(bancas.DaFase("segunda"));
        cenario.Completar(bancas.DaEtapa("hetero"), bancas.EtapaDa("hetero"));

        AnalisesComBancasDto lista = (await cenario.Listar()).Value!;

        lista.Analises.SelectMany(static analise => analise.Bancas).Where(static banca => banca.ProntaParaReceber)
            .Select(static banca => banca.BancaId).Should().Equal(bancas.DaFase("segunda"), bancas.DaEtapa("hetero"));
    }

    [Fact(DisplayName = "Cada banca traz o nome e a função de quem está em exercício, com a presidência primeiro")]
    public async Task Listar_TrazOsIntegrantesDeCadaBanca()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDaEtapa();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Completar(bancas.DaFase("segunda"));

        IReadOnlyList<BancaDaAnaliseDto> daFase = (await cenario.Listar()).Value!.Analises[0].Bancas;

        daFase[0].Integrantes.Should().BeEmpty();
        daFase[1].Integrantes.Select(static integrante => (integrante.Nome, integrante.Funcao.Codigo)).Should().Equal(
            ("Pessoa c", "PRESIDENCIA"), ("Pessoa a", "INTEGRANTE"), ("Pessoa b", "INTEGRANTE"));
    }

    [Fact(DisplayName = "Quem não pode consultar é recusado antes de ler a composição de qualquer banca")]
    public async Task Listar_SemAcesso_NaoLeComposicao()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDaEtapa());
        cenario.Responder(PermissaoSelecao.BancasConsultar, ResultadoDoAcesso.Negado);

        (await cenario.Listar()).IsFailure.Should().BeTrue();

        cenario.Composicoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O rótulo da análise é o nome do tipo de banca que o edital publicou")]
    public async Task Listar_Rotulo_NomePublicado()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste().ComBancaNaFase(
            "primeira", TiposDeBancaCopiadosDeTeste.Nomeada(TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), "Banca dos documentos"), Modalidades));

        AnaliseComBancasDto analise = (await cenario.Listar()).Value!.Analises.Single();

        analise.Rotulo.Should().Be("Banca dos documentos");
        analise.Tipo.Rotulo.Should().NotBe(analise.Rotulo);
    }

    [Fact(DisplayName = "Quem só consulta recebe a lista sem poder alterar")]
    public async Task Listar_SemPermissaoDeDesignar_NaoPodeAlterar()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDaEtapa());
        cenario.Responder(PermissaoSelecao.BancasDesignar, ResultadoDoAcesso.Negado);

        (await cenario.Listar()).Value!.Analises.Should().NotBeEmpty().And.OnlyContain(static analise => !analise.PodeAlterar);
    }

    [Theory(DisplayName = "A análise que julga recurso, de qualquer instância, aparece na lista marcada como tal e sem modo de distribuição")]
    [InlineData(TipoDeBanca.AnaliseDeRecursos)]
    [InlineData(TipoDeBanca.AnaliseDeRecursosDeSegundaInstancia)]
    public async Task Listar_AnaliseQueJulgaRecurso_SemModo(TipoDeBanca tipo)
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDaEtapa().ComBancaNaFase("recursos", tipo, null));

        (await cenario.Listar()).Value!.Analises.Select(static analise => (analise.JulgaRecurso, TemModo: analise.FormaDeEncaminhamento is not null))
            .Should().Equal((false, true), (true, false), (false, true));
    }

    [Fact(DisplayName = "Fora de fase organizada em chamadas, a lista traz a análise sem modo, e a consulta do modo não a encontra")]
    public async Task FaseSemChamadas_AnaliseSemModo()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste(organizadaEmChamadas: false)
            .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDocumental, Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        AnaliseComBancasDto analise = (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which;

        (analise.BancaDeclaradaId, analise.FormaDeEncaminhamento).Should().Be((bancas.DaFase("primeira"), null));
        (await cenario.Obter(bancas.DaFase("primeira"))).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
    }

    [Fact(DisplayName = "O histórico vem da mudança mais recente à mais antiga, com o modo anterior, quem definiu e quando")]
    public async Task Obter_ComHistorico()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDaEtapa();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Definir(bancas.DaFase("primeira"), FormaDeEncaminhamento.Manual, FormaDeEncaminhamento.Automatica);

        FormaDeEncaminhamentoLidaDto lida = (await cenario.Obter(bancas.DaFase("primeira"))).Value!;

        lida.ETag.Should().Be("\"2\"");
        (lida.Forma.Forma.Codigo, lida.Forma.Definida, lida.Forma.Aviso).Should().Be(("AUTOMATICA", true, null));
        lida.Forma.Mudancas.Select(static mudanca => (mudanca.Numero, mudanca.FormaAnterior?.Codigo, mudanca.Forma.Codigo, mudanca.DefinidaEm, mudanca.DefinidaPorNome))
            .Should().Equal(
                (2, "MANUAL", "AUTOMATICA", CenarioDaFormaDeEncaminhamento.Agora.AddDays(-9), "Rebeca de Teste"),
                (1, null, "MANUAL", CenarioDaFormaDeEncaminhamento.Agora.AddDays(-10), "Rebeca de Teste"));
    }

    [Fact(DisplayName = "O modo definido para uma banca que o edital retirou não vale para a banca que ficou: a análise volta ao manual, com o aviso")]
    public async Task Listar_DefinicaoDeBancaRetirada_VoltaAoManual()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDaEtapa());
        cenario.Definir(Guid.CreateVersion7(), FormaDeEncaminhamento.Automatica);

        (await cenario.Listar()).Value!.Analises.Select(static analise => analise.FormaDeEncaminhamento!)
            .Should().NotBeEmpty().And.OnlyContain(static forma => forma.Forma.Codigo == "MANUAL" && !forma.Definida && forma.Aviso != null);
    }

    [Fact(DisplayName = "Banca que existe sem identificar a análise, ou em outro lugar, responde como a que não existe")]
    public async Task Obter_BancaQueNaoIdentificaAAnalise_NaoEncontrada()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDaEtapa();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        Result<FormaDeEncaminhamentoLidaDto>[] recusas =
        [
            await cenario.Obter(Guid.CreateVersion7()),
            await cenario.Obter(bancas.DaFase("segunda")),
            await cenario.Obter(bancas.DaEtapa("hetero")),
            await cenario.Obter(bancas.DaFase("primeira"), bancas.EtapaDa("hetero")),
            await cenario.Obter(bancas.DaEtapa("hetero"), bancas.EtapaDa("hetero"), faseId: Guid.CreateVersion7()),
        ];

        recusas.Select(static recusa => recusa.Error!.Code).Should().AllBe(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        cenario.Roteiro.Should().NotContain("lê as mudanças");
    }

    [Fact(DisplayName = "Sem a permissão, a fase existente responde como a inexistente e nenhum modo é lido")]
    public async Task SemPermissao_IgualAoInexistente_SemLeitura()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDaEtapa();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        Guid banca = bancas.DaFase("primeira");
        DomainError faseInexistente = (await cenario.Listar(Guid.CreateVersion7())).Error!;
        DomainError bancaDeFaseInexistente = (await cenario.Obter(banca, faseId: Guid.CreateVersion7())).Error!;
        cenario.Responder(PermissaoSelecao.BancasConsultar, ResultadoDoAcesso.Negado);

        DomainError lista = (await cenario.Listar()).Error!;
        DomainError analise = (await cenario.Obter(banca)).Error!;

        (lista.Code, lista.Message).Should().Be((faseInexistente.Code, faseInexistente.Message)).And.Be(("ProcessoSeletivo.NaoEncontrado", lista.Message));
        (analise.Code, analise.Message).Should().Be((bancaDeFaseInexistente.Code, bancaDeFaseInexistente.Message));
        analise.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        cenario.Roteiro.Should().OnlyContain(static passo => passo == "lê a versão vigente");
    }

    [Fact(DisplayName = "Quem tem a permissão, mas está inscrito no processo, recebe a recusa do impedimento")]
    public async Task InscritoNoProcesso_Impedido()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDaEtapa();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Responder(PermissaoSelecao.BancasConsultar, ResultadoDoAcesso.Impedido);

        (await cenario.Listar()).Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);
        (await cenario.Obter(bancas.DaFase("primeira"))).Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);
        cenario.Roteiro.Should().OnlyContain(static passo => passo == "lê a versão vigente");
    }

    private static ConfiguracaoComBancasDeTeste DaFaseEDaEtapa() => new ConfiguracaoComBancasDeTeste()
        .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDocumental, Modalidades)
        .ComBancaNaFase("segunda", TipoDeBanca.AnaliseDocumental, Modalidades)
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]);
}
