namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As análises com bancas do processo inteiro, para quem cuida das bancas delas.</summary>
public sealed class AnalisesComBancasDoProcessoTests
{
    private static readonly string[] Modalidades = ["LI_PPI"];
    private static readonly UnidadeResponsavelSnapshot Ceps = UnidadesDeTeste.Ceps;
    private static readonly UnidadeResponsavelSnapshot Cga = UnidadesDeTeste.Cga;

    [Fact(DisplayName = "A lista segue a ordem do edital, com a fase, a etapa, a unidade e as bancas de cada análise")]
    public async Task Listar_DuasFases_TrazTudoNaOrdemDoEdital()
    {
        ConfiguracaoComBancasDeTeste bancas = DuasFasesDeDuasUnidades();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        IReadOnlyList<AnaliseComBancasDoProcessoDto> analises = (await cenario.ListarDoProcesso()).Value!.Analises;

        analises.Select(static analise => analise.BancaDeclaradaId).Should().Equal(
            bancas.DaFase("documental"), bancas.DaEtapa("hetero"), bancas.DaFase("matricula"), bancas.DaEtapa("entrevista"));
        analises.Select(static analise => (analise.Fase.Codigo, analise.Etapa?.Nome, analise.Unidade.Sigla)).Should().Equal(
            ("HABILITACAO", null, "CEPS"), ("HABILITACAO", "Etapa 1", "CGA"), ("MATRICULA", null, "CGA"), ("MATRICULA", "Etapa 2", "CEPS"));
        analises[1].Etapa!.Id.Should().Be(bancas.EtapaDa("hetero"));
        analises[1].Unidade.Should().Be(new UnidadeQueCuidaDasBancasDto(Cga.Sigla, Cga.Nome));
        analises[0].Fase.Id.Should().Be(cenario.FaseId);
        analises[0].Fase.Nome.Should().NotBeNullOrWhiteSpace();
        analises[0].Fase.OrganizadaEmChamadas.Should().BeTrue();
    }

    [Fact(DisplayName = "As bancas da mesma análise vêm numeradas, com o nome, as categorias e as modalidades")]
    public async Task Listar_DuasBancasNaMesmaAnalise_Numeradas()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("primeira", TipoDeBanca.AnaliseDocumental, Modalidades, "RENDA")
            .ComBancaNaFase("segunda", TipoDeBanca.AnaliseDocumental, Modalidades, "RENDA");

        AnaliseComBancasDoProcessoDto analise = (await new CenarioDaFormaDeEncaminhamento(bancas).ListarDoProcesso()).Value!.Analises.Single();

        analise.Bancas.Select(static banca => (banca.BancaId, banca.Numero))
            .Should().Equal((bancas.DaFase("primeira"), 1), (bancas.DaFase("segunda"), 2));
        analise.Categorias.Should().Equal("RENDA");
        analise.Modalidades.Should().Equal(Modalidades);
        analise.Rotulo.Should().Be(TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental).Nome);
    }

    [Fact(DisplayName = "Quem consulta numa só unidade recebe o que ela cuida em todas as fases, pela versão publicada, lida uma só vez")]
    public async Task Listar_UmaUnidade_SoOQueElaCuida()
    {
        ConfiguracaoComBancasDeTeste bancas = DuasFasesDeDuasUnidades();
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        cenario.SoNaUnidade(Cga, PermissaoSelecao.BancasConsultar);
        IReadOnlyList<AnaliseComBancasDoProcessoDto> daCga = (await cenario.ListarDoProcesso()).Value!.Analises;
        cenario.Processos.ReceivedCalls().Select(static chamada => chamada.GetMethodInfo().Name)
            .Should().Equal(
                nameof(IProcessoSeletivoRepository.ObterVersaoVigenteAsync),
                nameof(IProcessoSeletivoRepository.ListarBancasNoCadastroDaUnidadeAsync));
        cenario.SoNaUnidade(Ceps, PermissaoSelecao.BancasConsultar);
        IReadOnlyList<AnaliseComBancasDoProcessoDto> doCeps = (await cenario.ListarDoProcesso()).Value!.Analises;

        daCga.Select(static analise => analise.BancaDeclaradaId).Should().Equal(bancas.DaEtapa("hetero"), bancas.DaFase("matricula"));
        daCga.Should().OnlyContain(static analise => analise.Unidade.Sigla == "CGA");
        doCeps.Select(static analise => analise.BancaDeclaradaId).Should().Equal(bancas.DaFase("documental"), bancas.DaEtapa("entrevista"));
        doCeps.Should().OnlyContain(static analise => analise.Unidade.Sigla == "CEPS");
    }

    [Fact(DisplayName = "Cada unidade é consultada e registrada uma só vez, mesmo com bancas em várias fases")]
    public async Task Registro_VariasFasesDaMesmaUnidade_UmPorUnidade()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DuasFasesDeDuasUnidades());

        await cenario.ListarDoProcesso();

        cenario.Registros.Should().BeEquivalentTo<(Guid?, ResultadoDoAcesso)[]>(
            [[(Ceps.OrigemId, ResultadoDoAcesso.Permitido)], [(Cga.OrigemId, ResultadoDoAcesso.Permitido)]]);
        await cenario.Acesso.ReceivedWithAnyArgs(2).AvaliarAsync(default!, default, default);
    }

    [Fact(DisplayName = "Poder configurar o processo sem poder consultar as bancas não basta")]
    public async Task Listar_SoConfigurar_IgualAoInexistente()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DuasFasesDeDuasUnidades());
        cenario.SoNaUnidade(Ceps, PermissaoSelecao.ProcessosConfigurar);

        (await cenario.ListarDoProcesso()).Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
    }

    [Fact(DisplayName = "Quem está inscrito no processo recebe a recusa do impedimento")]
    public async Task Listar_Inscrito_Impedido()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DuasFasesDeDuasUnidades());
        cenario.Responder(PermissaoSelecao.BancasConsultar, ResultadoDoAcesso.Impedido);

        (await cenario.ListarDoProcesso()).Error!.Code.Should().Be(AcessoAoProcesso.Recusa(ResultadoDoAcesso.Impedido).Code);
    }

    [Theory(DisplayName = "O processo sem versão publicada, em rascunho ou inexistente, não é encontrado e não gera registro")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_SemVersaoVigente_SemRegistro(bool existe)
    {
        CenarioDaFormaDeEncaminhamento cenario = SemVersao(existe);

        Result<AnalisesComBancasDoProcessoDto> resultado = await cenario.ListarDoProcesso();

        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        cenario.Registros.Should().BeEmpty();
        await cenario.Acesso.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
    }

    [Fact(DisplayName = "A unidade sem banca no processo recebe a mesma resposta do processo que não existe")]
    public async Task Listar_UnidadeSemBanca_IgualAoInexistente()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste()
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]).ComUnidadeDasBancas("hetero", Cga));
        DomainError inexistente = (await SemVersao(existe: false).ListarDoProcesso()).Error!;
        cenario.SoNaUnidade(Ceps, PermissaoSelecao.BancasConsultar);

        DomainError recusa = (await cenario.ListarDoProcesso()).Error!;

        (recusa.Code, recusa.Message).Should().Be((inexistente.Code, inexistente.Message));
        cenario.Registros.Should().ContainSingle().Which.Should().Equal((Cga.OrigemId, ResultadoDoAcesso.Negado));
    }

    [Fact(DisplayName = "No processo sem banca alguma, quem consulta na unidade de uma fase recebe a lista vazia")]
    public async Task Listar_ProcessoSemBanca_ListaVazia()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(new ConfiguracaoComBancasDeTeste().ComOutraFase(2, "MATRICULA", Cga));
        cenario.SoNaUnidade(Cga, PermissaoSelecao.BancasConsultar);

        (await cenario.ListarDoProcesso()).Value!.Analises.Should().BeEmpty();
        cenario.Registros.Should().ContainSingle().Which.Should().Equal((Cga.OrigemId, ResultadoDoAcesso.Permitido));
    }

    [Theory(DisplayName = "A banca que não recebe convocados aparece na lista do processo e na lista da fase")]
    [InlineData(true, TipoDeBanca.AnaliseDeRecursos)]
    [InlineData(false, TipoDeBanca.AnaliseDocumental)]
    public async Task Listar_SemConvocados_Aparece(bool organizadaEmChamadas, TipoDeBanca tipo)
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste(organizadaEmChamadas).ComBancaNaFase("banca", tipo, Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        (await cenario.ListarDoProcesso()).Value!.Analises.Select(static analise => analise.BancaDeclaradaId)
            .Should().Equal(bancas.DaFase("banca"));
        (await cenario.Listar()).Value!.Analises.Select(static analise => analise.BancaDeclaradaId)
            .Should().Equal(bancas.DaFase("banca"));
    }

    private static CenarioDaFormaDeEncaminhamento SemVersao(bool existe)
    {
        CenarioDaFormaDeEncaminhamento cenario = new(DuasFasesDeDuasUnidades());
        cenario.Processos.ObterVersaoVigenteAsync(cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns((VersaoConfiguracao?)null);
        cenario.Processos.ExisteAsync(cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(existe);
        return cenario;
    }

    // Cada unidade cuida da banca de uma fase e da banca da etapa da fase conduzida pela outra.
    private static ConfiguracaoComBancasDeTeste DuasFasesDeDuasUnidades() => new ConfiguracaoComBancasDeTeste()
        .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]).ComUnidadeDasBancas("hetero", Cga)
        .ComOutraFase(2, "MATRICULA", Cga, "matricula")
        .ComEtapa(2, TipoDeBanca.Entrevista, Modalidades, ["entrevista"], "MATRICULA").ComUnidadeDasBancas("entrevista", Ceps);
}
