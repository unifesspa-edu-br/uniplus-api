namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;
using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RegistroDaSubstituicaoNaBancaTests
{
    [Fact]
    public async Task Registrar_SemAcesso_NaoCarregaComposicao()
    {
        Cenario c = new();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default, default, default, default);
        await c.Atuacoes.DidNotReceiveWithAnyArgs().ObterEmOutrasBancasAsync(default, default, default!, default!, default);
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
        RegistrarSubstituicaoNaBancaCommand comando = c.Comando with { Motivo = "motivo\0sigiloso" };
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

    [Fact]
    public async Task Registrar_TitularPorSuplenteDaBanca_GravaSemOutraConferencia()
    {
        Cenario c = new(comSuplente: true);
        Result<Guid> resultado = await c.Registrar();
        resultado.IsSuccess.Should().BeTrue();
        c.Repositorio.Received(1).AdicionarSubstituicao(Arg.Is<SubstituicaoNaBanca>(s =>
            s.DesignacaoSubstituidaId == c.Comando.SubstituidaId && s.DesignacaoSubstitutaId == c.Comando.SubstitutaId));
    }

    [Fact]
    public async Task Registrar_SubstitutaTitularEmBancaParalela_RecusaSemCifrarNemGravar()
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true);
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo);
        resultado.Errors[0].Error.Message.Should().NotContain(c.OutraBanca.ToString());
        await c.Repositorio.DidNotReceiveWithAnyArgs().CifrarMotivoAsync(default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Registrar_BancaSemOutraAtuacao_NaoLeAConfiguracaoPublicada()
    {
        Cenario c = new(comSuplente: true);
        (await c.Registrar()).IsSuccess.Should().BeTrue();
        await c.Processos.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
    }

    [Fact]
    public async Task Registrar_RecusasDeTodasAsConferencias_AcumulaNaOrdemDeEntrada()
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true);
        DesignacaoNaBanca suplente = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca titular = c.Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante);
        c.Compor(suplente, titular);
        c.Comando = c.Comando with { SubstituidaId = suplente.Id, SubstitutaId = titular.Id, Motivo = "motivo\0sigiloso" };
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular,
            ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente, ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo,
            ComposicaoDaBancaErrorCodes.MotivoInvalido);
    }

    private sealed class Cenario
    {
        private readonly Guid _processo = Guid.NewGuid();
        private readonly Guid _fase = Guid.NewGuid();
        private readonly Guid _banca;
        private readonly DateTimeOffset _agora = DateTimeOffset.UtcNow;
        private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        private readonly IUserContext _usuario = Substitute.For<IUserContext>();
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
        public IAtuacoesDaPessoaNasBancas Atuacoes { get; } = Substitute.For<IAtuacoesDaPessoaNasBancas>();
        public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
        public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
        public Guid OutraBanca { get; private set; }
        public RegistrarSubstituicaoNaBancaCommand Comando { get; set; }
        public RegistroDaSubstituicaoNaBancaHandler Servico { get; }

        public Cenario(Guid? banca = null, bool comSuplente = false)
        {
            _banca = banca ?? Guid.NewGuid();
            DesignacaoNaBanca substituida = Criar(TitularidadeNaBanca.Titular, comSuplente ? FuncaoNaBanca.Integrante : FuncaoNaBanca.Presidencia);
            DesignacaoNaBanca substituta = comSuplente ? Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante) :
                Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.VicePresidencia);
            Comando = new(_processo, _fase, null, _banca, substituida.Id, substituta.Id, _agora, _agora.AddDays(1), "motivo reservado");
            _fases.DaFaseAsync(_processo, _fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(_fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            Compor(substituida, substituta);
            Repositorio.CifrarMotivoAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(TextoSensivelCifrado.Reidratar([1]));
            Atuacoes.ObterEmOutrasBancasAsync(default, default, default!, default!, default).ReturnsForAnyArgs([]);
            _usuario.Issuer.Returns("emissor");
            _usuario.UserId.Returns("conta");
            Servico = new(Acesso, _fases, Repositorio, new AtuacoesDaSubstitutaNasBancas(Processos, Codecs, Atuacoes), _usuario, TimeProvider.System, Unidade);
        }

        public static async Task<Cenario> ComBancaParaleraAsync(bool comSuplente)
        {
            ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU",
                [BancasDeTeste.DaFase(TipoDeBanca.HomologacaoDasInscricoes, ChaveLocal.Criar("homologacao_2").Value!)], out _);
            EnvelopeReidratado envelope = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);
            Guid[] bancas = [.. envelope.Configuracao.Cronograma.CronogramaFases.SelectMany(f => f.BancasRequeridas).Select(b => b.Id)];
            Cenario cenario = new(bancas[0], comSuplente) { OutraBanca = bancas[1] };
            VersaoConfiguracao? versao = await ApoioDoFormularioApresentado.MockComVersaoVigente(cenario._processo, "{}")
                .ObterVersaoAtualAsync(cenario._processo, CancellationToken.None);
            cenario.Processos.ObterVersaoAtualAsync(default, default).ReturnsForAnyArgs(versao);
            cenario.Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(envelope));
            cenario.Atuacoes.ObterEmOutrasBancasAsync(default, default, default!, default!, default).ReturnsForAnyArgs(
                [new AtuacaoDaPessoaEmBanca(bancas[1], cenario._agora.AddDays(-1), null)]);
            return cenario;
        }

        public void Compor(params DesignacaoNaBanca[] designacoes) =>
            Repositorio.ObterParaMutacaoAsync(_processo, _fase, null, _banca, Arg.Any<CancellationToken>()).Returns(new ComposicaoDaBanca(_banca, designacoes, []));

        public DesignacaoNaBanca Criar(TitularidadeNaBanca titularidade, FuncaoNaBanca funcao)
        {
            PessoaDaBanca autora = new("emissor", "conta");
            DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, autora, titularidade, funcao, _agora.AddDays(-1), _agora.AddDays(2));
            designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), autora, _agora.AddDays(-1));
            return designacao;
        }

        public Task<Result<Guid>> Registrar() => Servico.Handle(Comando, CancellationToken.None);
        public void FalharAoSalvar(string restricao) => Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23P01", constraintName: restricao)));
    }
}
