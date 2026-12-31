namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RevogarDesignacaoNaBancaCommandHandlerTests
{
    [Fact]
    public async Task Handle_DesignacaoRevogada_PublicaBanca()
    {
        Cenario c = new();
        DesignacaoNaBanca designacao = c.Designacao(FuncaoNaBanca.Presidencia);
        c.Composicao([designacao], []);
        (Result resultado, IEnumerable<object> mensagens) = await c.RevogarComMensagens(designacao.Id);
        resultado.IsSuccess.Should().BeTrue();
        RefazerConvitesDasBancas pedido = mensagens.Should().ContainSingle().Which.Should().BeOfType<RefazerConvitesDasBancas>().Which;
        pedido.BancaIds.Should().Equal(designacao.BancaId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_RecusaOuFalhaAoGravar_NaoPublica(bool recusa)
    {
        Cenario c = new();
        DesignacaoNaBanca designacao = c.Designacao(FuncaoNaBanca.Presidencia, !recusa);
        c.Composicao([designacao], []);
        if (!recusa) c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());
        (Result resultado, IEnumerable<object> mensagens) = await c.RevogarComMensagens(designacao.Id);
        resultado.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia, false)]
    [InlineData(FuncaoNaBanca.VicePresidencia, true)]
    public async Task Handle_DesignacaoComSubstituicao_EncerraNoInstanteOuEsvazia(FuncaoNaBanca funcao, bool futura)
    {
        Cenario cenario = new();
        DesignacaoNaBanca presidencia = cenario.Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = cenario.Designacao(FuncaoNaBanca.VicePresidencia);
        SubstituicaoNaBanca substituicao = cenario.Substituicao(presidencia, vice, futura);
        DesignacaoNaBanca alvo = funcao == FuncaoNaBanca.Presidencia ? presidencia : vice;
        cenario.Composicao([presidencia, vice], [substituicao]);
        Result resultado = await cenario.Revogar(alvo.Id);
        resultado.IsSuccess.Should().BeTrue();
        substituicao.EncerradaEm.Should().Be(futura ? substituicao.IniciadaEm : Cenario.Agora);
        alvo.RevogadaPorContaId.Should().Be("conta");
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.Negado, ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ProcessoSeletivoErrorCodes.IdentidadeIncompleta)]
    public async Task Handle_AcessoRecusado_NaoConsultaComposicao(ResultadoDoAcesso acesso, string codigo)
    {
        Cenario cenario = new();
        cenario.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(acesso);
        Result resultado = await cenario.Revogar(Guid.NewGuid());
        resultado.Error!.Code.Should().Be(codigo);
        await cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default);
    }

    [Theory]
    [InlineData(false, ComposicaoDaBancaErrorCodes.DesignacaoEmMontagem)]
    [InlineData(true, ComposicaoDaBancaErrorCodes.DesignacaoJaRevogada)]
    public async Task Handle_DesignacaoNaoRevogavel_RetornaRecusa(bool revogada, string codigo)
    {
        Cenario cenario = new();
        DesignacaoNaBanca designacao = cenario.Designacao(FuncaoNaBanca.Presidencia, revogada);
        if (revogada) { designacao.Revogar(Cenario.Autora, Cenario.Agora); }
        cenario.Composicao([designacao], []);
        Result resultado = await cenario.Revogar(designacao.Id);
        resultado.Error!.Code.Should().Be(codigo);
        await cenario.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConflitoAoSalvar_DescartaRastreamentoERetornaConflito()
    {
        Cenario cenario = new();
        DesignacaoNaBanca designacao = cenario.Designacao(FuncaoNaBanca.Presidencia);
        cenario.Composicao([designacao], []);
        cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());
        Result resultado = await cenario.Revogar(designacao.Id);
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Handle_ComposicaoCarregada_LeRelogioDepoisDoRepositorio()
    {
        Cenario cenario = new();
        DesignacaoNaBanca designacao = cenario.Designacao(FuncaoNaBanca.Presidencia);
        cenario.Composicao([designacao], []);
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(Cenario.Agora);
        (await cenario.Revogar(designacao.Id, relogio)).IsSuccess.Should().BeTrue();
        Received.InOrder(() =>
        {
            _ = cenario.Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
            _ = relogio.GetUtcNow();
        });
    }

    private sealed class Cenario
    {
        internal static readonly DateTimeOffset Agora = new(2026, 1, 5, 0, 0, 0, TimeSpan.Zero);
        internal static PessoaDaBanca Autora => new("emissor", "conta");
        private readonly Guid _banca = Guid.NewGuid();
        private readonly Guid _processo = Guid.NewGuid();
        private readonly Guid _fase = Guid.NewGuid();
        private readonly IUnidadeDasBancasNaVersaoVigente _fases = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        private readonly IUserContext _usuario = Substitute.For<IUserContext>();
        internal IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        internal IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();

        internal Cenario()
        {
            _fases.DaFaseAsync(_processo, _fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(_fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            _usuario.Issuer.Returns("emissor");
            _usuario.UserId.Returns("conta");
        }

        internal DesignacaoNaBanca Designacao(FuncaoNaBanca funcao, bool designada = true)
        {
            DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, Autora, TitularidadeNaBanca.Titular, funcao, Agora.AddDays(-4), Agora.AddDays(10));
            if (designada) { designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Autora, Agora.AddDays(-4)); }
            return designacao;
        }

        internal SubstituicaoNaBanca Substituicao(DesignacaoNaBanca presidencia, DesignacaoNaBanca vice, bool futura) =>
            SubstituicaoNaBanca.Criar(_banca, presidencia.Id, vice.Id,
                PeriodoDaSubstituicao.Criar(Agora.AddDays(futura ? 1 : -1), Agora.AddDays(3)), Autora,
                TextoSensivelCifrado.Reidratar([1, 2]), Agora.AddDays(-2));

        internal void Composicao(DesignacaoNaBanca[] designacoes, SubstituicaoNaBanca[] substituicoes) =>
            Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(_processo, _fase, null, _banca, Arg.Any<CancellationToken>())
                .Returns(new ComposicaoDaBanca(_banca, designacoes, substituicoes));

        internal async Task<Result> Revogar(Guid id, TimeProvider? relogio = null) => (await new RevogacaoDaDesignacaoNaBancaHandler(
            AberturaDaComposicaoDeTeste.Montar(Acesso, _fases, Repositorio), _usuario, relogio ?? new FakeTimeProvider(Agora), Unidade)
            .Handle(new(_processo, _fase, null, _banca, id), CancellationToken.None)).Resposta;

        internal Task<(Result Resposta, IEnumerable<object> Mensagens)> RevogarComMensagens(Guid id) =>
            new RevogacaoDaDesignacaoNaBancaHandler(AberturaDaComposicaoDeTeste.Montar(Acesso, _fases, Repositorio), _usuario,
                new FakeTimeProvider(Agora), Unidade).Handle(new(_processo, _fase, null, _banca, id), CancellationToken.None);
    }
}
