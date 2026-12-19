namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaCascataDeRemanejamento;

public sealed class DefinirPreenchimentoDasVagasCommandHandlerTests
{
    private static ProcessoSeletivo ProcessoComOferta()
    {
        ProcessoSeletivo processo = NovoProcesso();
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, BaseLegal = "Resolução" }, 40).Value!;
        ConfiguracaoDistribuicaoVagas oferta = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(), Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        processo.DefinirDistribuicaoVagas([oferta], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DefinirPreenchimentoDasVagasCommand Pedido(Guid id) => new(id, new("OCUPACAO", "v1"), ["AC"],
        new("QUADRO", "v1"), [new("AC", null)], null);

    private static Mocks Preparar(ProcessoSeletivo processo)
    {
        Mocks mocks = NovosMocks(processo, processo.Id);
        RegraCatalogo ocupacao = RegraCatalogo.Criar("OCUPACAO", "v1", TipoRegra.RegraOcupacaoVagas, Json("""{"ordem_de_ocupacao":["AC"]}"""), Json("[]"), "base");
        RegraCatalogo quadro = RegraCatalogo.Criar("QUADRO", "v1", TipoRegra.RegraQuadroRemanejamento, Json("""{"quadro_de_remanejamento":[{"modalidade":"AC"}]}"""), Json("[]"), "base");
        mocks.RegraCatalogoReader.ObterAsync("OCUPACAO", "v1", Arg.Any<CancellationToken>()).Returns(ocupacao);
        mocks.RegraCatalogoReader.ObterAsync("QUADRO", "v1", Arg.Any<CancellationToken>()).Returns(quadro);
        return mocks;
    }

    private static Task<Result> Executar(DefinirPreenchimentoDasVagasCommand pedido, Mocks mocks) =>
        DefinirPreenchimentoDasVagasCommandHandler.Handle(pedido, mocks.Repository, mocks.RegraCatalogoReader, mocks.UnitOfWork, CancellationToken.None);

    [Fact]
    public async Task Handle_DeclaracaoValida_GravaEConsultaCadaRegraUmaVez()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        Mocks mocks = Preparar(processo);
        Result resultado = await Executar(Pedido(processo.Id), mocks);
        resultado.IsSuccess.Should().BeTrue();
        processo.Preenchimento.Should().NotBeNull();
        await mocks.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await mocks.RegraCatalogoReader.Received(1).ObterAsync("OCUPACAO", "v1", Arg.Any<CancellationToken>());
        await mocks.RegraCatalogoReader.Received(1).ObterAsync("QUADRO", "v1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SegundaDeclaracao_SubstituiIntegralmente()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        Mocks mocks = Preparar(processo);
        (await Executar(Pedido(processo.Id), mocks)).IsSuccess.Should().BeTrue();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        (await Executar(Pedido(processo.Id), mocks)).IsSuccess.Should().BeTrue();
        processo.Preenchimento.Should().NotBeSameAs(anterior);
        await mocks.UnitOfWork.Received(2).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RegrasNaoCitadas_RecusaSemConsultarOuSalvar()
    {
        ProcessoSeletivo processo = NovoProcesso();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await Executar(new(processo.Id, null, null, null, null, null), mocks);
        resultado.Errors.Should().Contain(erro => erro.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria);
        await mocks.RegraCatalogoReader.DidNotReceiveWithAnyArgs().ObterAsync(default!, default!, default);
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_LinhaNula_RecusaCodigoInvalido()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        Mocks mocks = Preparar(processo);
        Result resultado = await Executar(Pedido(processo.Id) with { QuadroDeRemanejamento = [null] }, mocks);
        resultado.Errors.Should().Contain(erro => erro.Error.Code == PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido);
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RegraInexistente_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        Mocks mocks = Preparar(processo);
        Result resultado = await Executar(Pedido(processo.Id) with { RegraDeOcupacao = new("INEXISTENTE", "v1") }, mocks);
        resultado.Errors.Should().Contain(erro => erro.Error.Code == PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada);
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ProcessoInexistente_RecusaAntesDoCatalogo()
    {
        Guid id = Guid.CreateVersion7();
        Mocks mocks = NovosMocks(null, id);
        Result resultado = await Executar(Pedido(id), mocks);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await mocks.RegraCatalogoReader.DidNotReceiveWithAnyArgs().ObterAsync(default!, default!, default);
    }
    [Fact]
    public async Task Handle_ProcessoPublicado_RecusaAntesDoCatalogo()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await Executar(Pedido(processo.Id), mocks);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
        await mocks.RegraCatalogoReader.DidNotReceiveWithAnyArgs().ObterAsync(default!, default!, default);
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

}
