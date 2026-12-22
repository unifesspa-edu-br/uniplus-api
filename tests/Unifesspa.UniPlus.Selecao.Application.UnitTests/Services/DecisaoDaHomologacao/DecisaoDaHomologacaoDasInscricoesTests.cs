namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class DecisaoDaHomologacaoDasInscricoesTests
{
    [Fact]
    public async Task DecidirAsync_VersaoMudouEDeclaracaoInvalida_AcumulaSemConsultarInscricoes()
    {
        CenarioDecisao c = await CenarioDecisao.CriarAsync();
        c.Ato.Negar();
        PedidoDaDecisao pedido = PedidoDaDecisao.De("invalido", c.Motivo, [c.Id], CenarioDecisao.Texto);
        Result<ReciboDasDecisoesDto> resultado = await c.DecidirAsync(pedido);
        resultado.Errors.Select(x => x.Error.Code).Should().Equal(pedido.RecusasDaDeclaracao().Single().Error.Code,
            AtoDaBancaErrorCodes.ConfiguracaoMudou, AtoDaBancaErrorCodes.DesignacaoMudou);
        c.SemDadosSensiveis(resultado);
        c.Decisoes.DidNotReceive().Adicionar(Arg.Any<DecisaoDaHomologacaoDaInscricao>());
        await c.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }
}

public sealed class DecidirHomologacaoDasInscricoesCommandHandlerTests
{
    [Fact]
    public async Task Handle_Recusa_TravaAntesDoRelogioENaoSalva()
    {
        CenarioDecisao c = await CenarioDecisao.CriarAsync();
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(DateTimeOffset.UtcNow);
        Result<ReciboDasDecisoesDto> resultado = await c.ExecutarHandlerAsync(relogio);
        Received.InOrder(() => { _ = c.Processos.TravarSemImpedirLinhasFilhasAsync(c.Processo, default); _ = c.Composicoes.TravarParaDecidirAsync(c.Processo, c.Ato.Ato.Vinculos.BancaId, default); relogio.GetUtcNow(); });
        resultado.IsFailure.Should().BeTrue();
        await c.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        c.SemDadosSensiveis(resultado);
    }
}

internal sealed class CenarioDecisao
{
    internal const string Texto = "texto sentinela privado";
    internal readonly CenarioDaConferenciaDoAto Ato = new();
    internal readonly IInscricaoRepository Inscricoes = Substitute.For<IInscricaoRepository>();
    internal readonly IDecisoesDaHomologacaoRepository Decisoes = Substitute.For<IDecisoesDaHomologacaoRepository>();
    internal readonly IProcessoSeletivoRepository Processos = Substitute.For<IProcessoSeletivoRepository>();
    internal readonly IComposicaoDaBancaRepository Composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    internal readonly IUnitOfWork UnitOfWork = Substitute.For<IUnitOfWork>();
    internal readonly Guid Id = Guid.NewGuid();
    internal readonly Guid Motivo = Guid.NewGuid();
    internal Guid Processo => Ato.Apuracao.ProcessoId;
    private DecisaoDaHomologacaoDasInscricoes _servico = null!;

    internal static async Task<CenarioDecisao> CriarAsync()
    {
        CenarioDecisao c = new();
        await c.Ato.PrepararAsync();
        c.Configurar();
        return c;
    }

    private void Configurar()
    {
        ICifradorDeTextoSensivel cifrador = Substitute.For<ICifradorDeTextoSensivel>();
        ConferenciaDasCondicoesDoAto condicoes = new(new(new(Processos, Ato.Apuracao.Produtos.Codecs)), Ato.Apuracao.Resolvedor(), new(Ato.Motivos), Ato.Fases, Ato.Acesso);
        DisponibilidadeDasInscricoes disponibilidade = new(new(Inscricoes), new(Substitute.For<IComprovanteDaInscricaoRepository>()));
        ConferenciaDasInscricoesDaDecisao inscricoes = new(disponibilidade, Substitute.For<IApuracaoDaHomologacao>(), Decisoes, new(cifrador));
        GravacaoDasDecisoes gravacao = new(cifrador, Decisoes, Substitute.For<IGravacaoDosDadosCalculadosDoEnquadramento>(), Substitute.For<IUserContext>(), UnitOfWork);
        _servico = new(condicoes, inscricoes, gravacao);
    }

    internal Task<Result<ReciboDasDecisoesDto>> DecidirAsync(PedidoDaDecisao pedido) =>
        _servico.DecidirAsync(pedido, Ato.Ato, Processo, DateTimeOffset.UtcNow, default);

    internal Task<Result<ReciboDasDecisoesDto>> ExecutarHandlerAsync(TimeProvider relogio) =>
        DecidirHomologacaoDasInscricoesCommandHandler.Handle(new(Processo, Ato.Ato, "invalido", Motivo, [Id], Texto), _servico, Processos, Composicoes, UnitOfWork, relogio, default);

    internal void SemDadosSensiveis(Result<ReciboDasDecisoesDto> resultado)
    {
        foreach (FieldError erro in resultado.Errors)
            erro.Error.Message.Should().NotContain(Texto).And.NotContain(Id.ToString());
    }
}
