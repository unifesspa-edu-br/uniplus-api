namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Quem vê e define o modo de distribuição quando a etapa declara a unidade que cuida das bancas dela; a fase é do CEPS.</summary>
public sealed class FormaDeEncaminhamentoPorUnidadeTests
{
    private static readonly string[] Modalidades = ["LI_PPI"];
    private static readonly UnidadeResponsavelSnapshot DaFase = UnidadesDeTeste.Ceps;
    private static readonly UnidadeResponsavelSnapshot DaEtapa = UnidadesDeTeste.Cga;

    [Fact(DisplayName = "Cada unidade recebe só as análises de que cuida, e quem tem as duas recebe todas")]
    public async Task Listar_DuasUnidadesNaFase_CadaUmaAsSuas()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDeOutraUnidade();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        AnalisesComBancasDto deAmbas = (await cenario.Listar()).Value!;

        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar);
        AnalisesComBancasDto deQuemCuidaDaEtapa = (await cenario.Listar()).Value!;
        cenario.SoNaUnidade(DaFase, PermissaoSelecao.BancasConsultar);
        AnalisesComBancasDto deQuemCuidaDaFase = (await cenario.Listar()).Value!;

        Bancas(deAmbas).Should().Equal(bancas.DaFase("documental"), bancas.DaEtapa("hetero"));
        Bancas(deQuemCuidaDaEtapa).Should().Equal(bancas.DaEtapa("hetero"));
        Bancas(deQuemCuidaDaFase).Should().Equal(bancas.DaFase("documental"));
    }

    [Fact(DisplayName = "A análise da etapa que declara unidade traz a sigla e o nome dela")]
    public async Task Listar_EtapaComUnidade_TrazAUnidadeDaEtapa()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaEtapaDeOutraUnidade());

        (await cenario.Listar()).Value!.Analises.Should().ContainSingle()
            .Which.Unidade.Should().Be(new UnidadeQueCuidaDasBancasDto(DaEtapa.Sigla, DaEtapa.Nome));
    }

    [Fact(DisplayName = "Sem unidade declarada na etapa, a análise dela e a da fase trazem a unidade da fase")]
    public async Task Listar_SemUnidadeNaEtapa_TrazAUnidadeDaFase()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(SemUnidadeDeclarada());
        UnidadeQueCuidaDasBancasDto daFase = new(DaFase.Sigla, DaFase.Nome);

        (await cenario.Listar()).Value!.Analises.Select(static analise => analise.Unidade).Should().Equal(daFase, daFase);
    }

    [Fact(DisplayName = "Na mesma fase com duas unidades, cada análise traz a sua")]
    public async Task Listar_DuasUnidadesNaFase_CadaAnaliseTrazASua()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDeOutraUnidade());

        (await cenario.Listar()).Value!.Analises.Select(static analise => (analise.EtapaId is null, analise.Unidade))
            .Should().Equal(
                (true, new UnidadeQueCuidaDasBancasDto(DaFase.Sigla, DaFase.Nome)),
                (false, new UnidadeQueCuidaDasBancasDto(DaEtapa.Sigla, DaEtapa.Nome)));
    }

    [Fact(DisplayName = "Quem cuida das bancas da etapa consulta e define o modo dela; a unidade da fase recebe não encontrada")]
    public async Task ObterEDefinir_EtapaDeOutraUnidade_SoQuemCuida()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDeOutraUnidade();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        (Guid banca, Guid etapa) = (bancas.DaEtapa("hetero"), bancas.EtapaDa("hetero"));

        cenario.SoNaUnidade(DaFase, PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);
        Result<FormaDeEncaminhamentoLidaDto> obtidaPelaFase = await cenario.Obter(banca, etapa);
        Result<FormaDeEncaminhamentoLidaDto> definidaPelaFase = await DefinirAsync(cenario, banca, etapa);
        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);
        Result<FormaDeEncaminhamentoLidaDto> definidaPelaEtapa = await DefinirAsync(cenario, banca, etapa);

        obtidaPelaFase.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        definidaPelaFase.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        definidaPelaEtapa.IsSuccess.Should().BeTrue();
        (await cenario.Obter(banca, etapa)).Value!.Forma.Forma.Codigo.Should().Be("AUTOMATICA");
    }

    [Fact(DisplayName = "Quem cuida das bancas da etapa não consulta nem define o modo da análise que é da fase")]
    public async Task ObterEDefinir_AnaliseDaFase_SoAUnidadeDaFase()
    {
        ConfiguracaoComBancasDeTeste bancas = DaFaseEDeOutraUnidade();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);

        (await cenario.Obter(bancas.DaFase("documental"))).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        (await DefinirAsync(cenario, bancas.DaFase("documental"), etapa: null)).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        cenario.Formas.Definicoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Na mesma lista, a pessoa pode alterar uma análise e só consultar a outra")]
    public async Task Listar_DesignaSoNumaUnidade_PodeAlterarPorAnalise()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDeOutraUnidade());
        cenario.Responder(PermissaoSelecao.BancasDesignar, ResultadoDoAcesso.Negado, DaFase);

        (await cenario.Listar()).Value!.Analises.Select(static analise => (analise.EtapaId is null, analise.PodeAlterar))
            .Should().Equal((true, false), (false, true));
    }

    [Fact(DisplayName = "Quando todas as análises são de outra unidade, a da fase recebe a mesma resposta da fase que não existe")]
    public async Task Listar_NenhumaAnaliseAlcancada_IgualAoInexistente()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaEtapaDeOutraUnidade());
        DomainError inexistente = (await cenario.Listar(Guid.CreateVersion7())).Error!;
        cenario.SoNaUnidade(DaFase, PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);

        DomainError recusa = (await cenario.Listar()).Error!;

        (recusa.Code, recusa.Message).Should().Be((inexistente.Code, inexistente.Message));
        cenario.Roteiro.Should().NotContain("lê a forma em vigor");
    }

    [Fact(DisplayName = "A análise que não tem modo também só aparece para a unidade que cuida das bancas dela")]
    public async Task Listar_AnaliseSemModo_SoAUnidadeDela()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste(organizadaEmChamadas: false)
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]).ComUnidadeDasBancas("hetero", DaEtapa);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar);
        AnaliseComBancasDto analise = (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which;
        cenario.SoNaUnidade(DaFase, PermissaoSelecao.BancasConsultar);

        (analise.BancaDeclaradaId, analise.FormaDeEncaminhamento).Should().Be((bancas.DaEtapa("hetero"), null));
        (await cenario.Listar()).IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "Na fase sem análise com banca, vale a unidade da fase")]
    public async Task Listar_SemAnalise_DecideNaUnidadeDaFase()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste());

        cenario.SoNaUnidade(DaFase, PermissaoSelecao.BancasConsultar);
        (await cenario.Listar()).Value!.Analises.Should().BeEmpty();
        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar);
        (await cenario.Listar()).IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "Sem unidade declarada na etapa, a da fase continua a ver e a definir tudo")]
    public async Task SemUnidadeDeclarada_ValeADaFase()
    {
        ConfiguracaoComBancasDeTeste bancas = SemUnidadeDeclarada();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.SoNaUnidade(DaFase, PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);

        AnalisesComBancasDto lista = (await cenario.Listar()).Value!;

        Bancas(lista).Should().Equal(bancas.DaFase("documental"), bancas.DaEtapa("hetero"));
        lista.Analises.Should().OnlyContain(static analise => analise.PodeAlterar);
        cenario.Registros.Should().ContainSingle("as duas análises são da mesma unidade");
        (await DefinirAsync(cenario, bancas.DaEtapa("hetero"), bancas.EtapaDa("hetero"))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O acesso permitido é registrado uma vez por unidade, sem gravar a recusa da outra")]
    public async Task Registro_UmaPermitidaPorUnidade_SemARecusa()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDeOutraUnidade());

        await cenario.Listar();
        cenario.Registros.Should().BeEquivalentTo<(Guid?, ResultadoDoAcesso)[]>(
            [[(DaFase.OrigemId, ResultadoDoAcesso.Permitido)], [(DaEtapa.OrigemId, ResultadoDoAcesso.Permitido)]]);

        cenario.Registros.Clear();
        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasConsultar);
        await cenario.Listar();
        cenario.Registros.Should().BeEquivalentTo<(Guid?, ResultadoDoAcesso)[]>([[(DaEtapa.OrigemId, ResultadoDoAcesso.Permitido)]]);
    }

    [Fact(DisplayName = "Sem permissão em unidade alguma, a recusa de cada uma é registrada numa só vez; a fase inexistente não registra")]
    public async Task Registro_NenhumaPermitida_AsRecusas()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDeOutraUnidade());
        await cenario.Listar(Guid.CreateVersion7());
        cenario.Registros.Should().BeEmpty();
        cenario.Responder(PermissaoSelecao.BancasConsultar, ResultadoDoAcesso.Negado);

        await cenario.Listar();

        cenario.Registros.Should().ContainSingle().Which.Should().BeEquivalentTo<(Guid?, ResultadoDoAcesso)>(
            [(DaFase.OrigemId, ResultadoDoAcesso.Negado), (DaEtapa.OrigemId, ResultadoDoAcesso.Negado)]);
    }

    [Fact(DisplayName = "O processo sem versão vigente responde como o que não existe")]
    public async Task Listar_SemVersaoVigente_IgualAoInexistente()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DaFaseEDeOutraUnidade());
        cenario.Processos.ObterVersaoVigenteAsync(cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        cenario.Processos.ExisteAsync(cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(true);

        (await cenario.Listar()).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        cenario.Registros.Should().BeEmpty();
    }

    private static Task<Result<FormaDeEncaminhamentoLidaDto>> DefinirAsync(CenarioDaFormaDeEncaminhamento cenario, Guid banca, Guid? etapa) =>
        cenario.Definir(banca, FormaDeEncaminhamento.Automatica, DefinicaoDaFormaDeEncaminhamentoTests.Lida(0), etapa);

    private static IEnumerable<Guid> Bancas(AnalisesComBancasDto lista) => lista.Analises.Select(static analise => analise.BancaDeclaradaId);

    private static ConfiguracaoComBancasDeTeste SemUnidadeDeclarada() => new ConfiguracaoComBancasDeTeste()
        .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]);

    private static ConfiguracaoComBancasDeTeste DaFaseEDeOutraUnidade() => SemUnidadeDeclarada().ComUnidadeDasBancas("hetero", DaEtapa);

    private static ConfiguracaoComBancasDeTeste DaEtapaDeOutraUnidade() => new ConfiguracaoComBancasDeTeste()
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]).ComUnidadeDasBancas("hetero", DaEtapa);
}
