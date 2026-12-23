namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ObterResumoDosCadastrosQueryHandlerTests
{
    private static readonly Guid PrimeiraChamada = Guid.CreateVersion7();
    private static readonly Guid SegundaChamada = Guid.CreateVersion7();

    [Fact]
    public async Task Handle_CadastrosDeDuasChamadas_TrazCadaChamadaECadaModalidadeUmaVez()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        Guid versao = cenario.Publicar();
        Receber(cenario, new(SegundaChamada, versao, "LB_PPI"), new(PrimeiraChamada, versao, "LB_PPI"), new(PrimeiraChamada, versao, "AC"));
        cenario.Reader.ContarEmAnaliseAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, int> { [cenario.Designacao!.Id] = 3 });

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new[] { PrimeiraChamada, SegundaChamada }.Order().Select(static id => new ChamadaNoResumoDto(id, true, 5)));
        resumo.Modalidades.Should().Equal(new ModalidadeDoCadastroDto("AC", "AC"), new ModalidadeDoCadastroDto("LB_PPI", "LB_PPI"));
        resumo.MinhasEmAnalise.Should().Be(3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_QuemConsulta_DizSeConduzEOlhaSoOsCadastrosQueVe(bool conduz)
    {
        CenarioDaConsultaDosCadastros cenario = conduz
            ? new(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConduzir) : new(PermissaoSelecao.AvaliacoesAvaliar);

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Should().BeEquivalentTo(new ResumoDosCadastrosDto(0, conduz, [], []));
        await cenario.Reader.Received(1).ListarOrigensAsync(
            new CadastrosVisiveis(cenario.Banca.Id, cenario.Designacao!.Id, conduz), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_BancaEmQueAPresidenciaDistribui_NaoPermiteAssumir()
    {
        CenarioDaConsultaDosCadastros cenario = new(
            BancaQueAvaliaCadastrosDeTeste.Criar(limite: null, forma: "MANUAL"), PermissaoSelecao.AvaliacoesAvaliar);
        Receber(cenario, new OrigemDosCadastros(PrimeiraChamada, cenario.Publicar(), "AC"));

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(PrimeiraChamada, false, null));
    }

    [Fact]
    public async Task Handle_VersaoDaChamadaSemABanca_NaoPermiteAssumir()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        Receber(cenario, new OrigemDosCadastros(PrimeiraChamada, cenario.Processo.Publicar([]), "AC"));

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(PrimeiraChamada, false, null));
    }

    [Fact]
    public async Task Handle_SemDesignacaoEmExercicio_RespondeComoProcessoInexistente()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar) { Designacao = null };

        (await cenario.ResumirAsync()).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
    }

    private static void Receber(CenarioDaConsultaDosCadastros cenario, params OrigemDosCadastros[] origens) =>
        cenario.Reader.ListarOrigensAsync(default!, default).ReturnsForAnyArgs(origens);
}
