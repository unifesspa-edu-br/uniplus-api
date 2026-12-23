namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

public sealed class ObterResumoDosCadastrosQueryHandlerTests
{
    // Os identificadores vêm na ordem inversa dos números, para que a ordem esperada só possa sair do número.
    private static readonly Guid PrimeiraChamada = new("00000000-0000-7000-8000-000000000002");
    private static readonly Guid SegundaChamada = new("00000000-0000-7000-8000-000000000001");

    [Fact]
    public async Task Handle_CadastrosDeDuasChamadas_TrazCadaChamadaECadaModalidadeUmaVez()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        Guid versao = cenario.Publicar();
        Receber(cenario, Origem(SegundaChamada, 2, versao, "LB_PPI"), Origem(PrimeiraChamada, 1, versao, "LB_PPI"),
            Origem(PrimeiraChamada, 1, versao, "AC"));
        cenario.Reader.ContarEmAnaliseAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, int> { [cenario.Designacao!.Id] = 3 });

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(PrimeiraChamada, 1, true, 5, Hoje),
            new ChamadaNoResumoDto(SegundaChamada, 2, true, 5, Hoje));
        resumo.Modalidades.Should().Equal(new ModalidadeDoCadastroDto("AC", "AC"), new ModalidadeDoCadastroDto("LB_PPI", "LB_PPI"));
        resumo.MinhasEmAnalise.Should().Be(3);
    }

    [Fact]
    public async Task Handle_ChamadasComOMesmoNumero_DesempataPeloIdentificador()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        Guid versao = cenario.Publicar();
        Receber(cenario, Origem(PrimeiraChamada, 1, versao, "AC"), Origem(SegundaChamada, 1, versao, "AC"));

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Select(static chamada => chamada.Id).Should().Equal(SegundaChamada, PrimeiraChamada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_QuemConsulta_DizSeConduzEOlhaOsCadastrosDaBanca(bool conduz)
    {
        CenarioDaConsultaDosCadastros cenario = conduz
            ? new(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConduzir) : new(PermissaoSelecao.AvaliacoesAvaliar);

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Should().BeEquivalentTo(new ResumoDosCadastrosDto(0, conduz, [], []));
        await cenario.Reader.Received(1).ListarOrigensAsync(
            new CadastrosVisiveis(cenario.Banca.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_BancaEmQueAPresidenciaDistribui_NaoPermiteAssumir()
    {
        CenarioDaConsultaDosCadastros cenario = new(
            BancaQueAvaliaCadastrosDeTeste.Criar(limite: null, forma: "MANUAL"), PermissaoSelecao.AvaliacoesAvaliar);
        Receber(cenario, Origem(PrimeiraChamada, 1, cenario.Publicar(), "AC"));

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(PrimeiraChamada, 1, false, null, Hoje));
    }

    [Fact]
    public async Task Handle_EnvioEmAndamento_DizODiaEmQueAAnaliseComecaENaoPermiteAssumir()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        cenario.ReceberDasChamadas(new DateTimeOffset(2027, 2, 5, 23, 59, 0, TimeSpan.Zero), Origem(PrimeiraChamada, 1, cenario.Publicar(), "AC"));

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(PrimeiraChamada, 1, false, 5, new DateOnly(2027, 2, 6)));
    }

    [Fact]
    public async Task Handle_BancaDePreAnalise_PermiteAssumir()
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaDePreAnaliseDeTeste.Criar(), PermissaoSelecao.AvaliacoesAvaliar);
        Receber(cenario, Origem(PrimeiraChamada, 1, cenario.Publicar(), "AC"));

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(PrimeiraChamada, 1, true, null, null));
    }

    [Fact]
    public async Task Handle_VersaoDaChamadaSemABanca_NaoPermiteAssumir()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        Receber(cenario, Origem(PrimeiraChamada, 1, cenario.Processo.Publicar([]), "AC"));

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(PrimeiraChamada, 1, false, null, null));
    }

    [Fact]
    public async Task Handle_SemDesignacaoEmExercicio_RespondeComoProcessoInexistente()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar) { Designacao = null };

        (await cenario.ResumirAsync()).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
    }

    // O envio das chamadas do cenário terminou na véspera da consulta.
    private static readonly DateOnly Hoje = new(2027, 2, 2);

    private static OrigemDosCadastros Origem(Guid chamada, int numero, Guid versao, string modalidade) =>
        new(chamada, NumeroDaChamada.Criar(numero).Value!, versao, modalidade);

    private static void Receber(CenarioDaConsultaDosCadastros cenario, params OrigemDosCadastros[] origens) =>
        cenario.ReceberDasChamadas(fimDoEnvio: null, origens);
}
