namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SubstituicaoDaPresidenciaTests
{
    [Fact]
    public async Task Registrar_SemAcesso_NaoCarregaComposicao()
    {
        Cenario c = new();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Registrar_DadosValidos_GravaEDevolveId()
    {
        Cenario c = new();
        Result<Guid> resultado = await c.Registrar();
        resultado.IsSuccess.Should().BeTrue();
        c.Repositorio.Received(1).AdicionarSubstituicao(Arg.Is<SubstituicaoNaBanca>(s => s.Id == resultado.Value));
        await c.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_MotivoInvalido_NaoExpoeTexto()
    {
        Cenario c = new();
        RegistrarSubstituicaoDaPresidenciaCommand comando = c.Comando with { Motivo = "motivo\0sigiloso" };
        comando.ToString().Should().NotContain(comando.Motivo);
        Result<Guid> resultado = await c.Servico.Handle(comando, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.MotivoInvalido);
        resultado.Error.ToString().Should().NotContain(comando.Motivo);
        await c.Repositorio.DidNotReceiveWithAnyArgs().CifrarMotivoAsync(default!, default);
    }

    [Theory]
    [InlineData("ex_substituicoes_na_banca_periodo", true)]
    [InlineData("ex_substituicoes_na_banca_substituta_periodo", false)]
    public async Task Registrar_RestricaoDeExclusao_RecusaPeriodo(string restricao, bool substituida)
    {
        Cenario c = new();
        c.FalharAoSalvar(restricao);
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PeriodoSobreposto);
        resultado.Error.Message.Should().Contain((substituida ? c.Comando.SubstituidaId : c.Comando.SubstitutaId).ToString());
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Registrar_ConflitoDeRevisao_DescartaERecusa()
    {
        Cenario c = new();
        c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new DbUpdateConcurrencyException());
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Registrar_RestricaoDesconhecida_PropagaExcecao()
    {
        Cenario c = new();
        c.FalharAoSalvar("desconhecida");
        await Assert.ThrowsAsync<DbUpdateException>(() => c.Registrar());
    }

    private sealed class Cenario
    {
        private readonly Guid _processo = Guid.NewGuid();
        private readonly Guid _fase = Guid.NewGuid();
        private readonly Guid _banca = Guid.NewGuid();
        private readonly DateTimeOffset _agora = DateTimeOffset.UtcNow;
        private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        private readonly IUserContext _usuario = Substitute.For<IUserContext>();
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
        public RegistrarSubstituicaoDaPresidenciaCommand Comando { get; }
        public SubstituicaoDaPresidenciaHandler Servico { get; }

        public Cenario()
        {
            PessoaDaBanca autora = new("emissor", "conta");
            DesignacaoNaBanca presidente = Criar(FuncaoNaBanca.Presidencia, autora);
            DesignacaoNaBanca vice = Criar(FuncaoNaBanca.VicePresidencia, autora);
            Comando = new(_processo, _fase, null, _banca, presidente.Id, vice.Id, _agora, _agora.AddDays(1), "motivo reservado");
            _fases.DaFaseAsync(_processo, _fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(_fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            Repositorio.ObterParaMutacaoAsync(_processo, _fase, null, _banca, Arg.Any<CancellationToken>()).Returns(new ComposicaoDaBanca(_banca, [presidente, vice], []));
            Repositorio.CifrarMotivoAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(TextoSensivelCifrado.Reidratar([1]));
            _usuario.Issuer.Returns("emissor");
            _usuario.UserId.Returns("conta");
            Servico = new(Acesso, _fases, Repositorio, _usuario, TimeProvider.System, Unidade);
        }

        private DesignacaoNaBanca Criar(FuncaoNaBanca funcao, PessoaDaBanca autora)
        {
            DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, autora, TitularidadeNaBanca.Titular, funcao, _agora.AddDays(-1), _agora.AddDays(2));
            designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), autora, _agora.AddDays(-1));
            return designacao;
        }

        public Task<Unifesspa.UniPlus.Kernel.Results.Result<Guid>> Registrar() => Servico.Handle(Comando, CancellationToken.None);
        public void FalharAoSalvar(string restricao) => Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23P01", constraintName: restricao)));
    }
}
