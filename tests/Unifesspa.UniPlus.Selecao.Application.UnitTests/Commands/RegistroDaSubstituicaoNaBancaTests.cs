namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RegistroDaSubstituicaoNaBancaTests
{
    [Fact]
    public async Task Registrar_SemAcesso_NaoCarregaComposicao()
    {
        Cenario c = new();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default);
        await c.Repositorio.DidNotReceiveWithAnyArgs().TravarParaEncaminharAsync(default, default!, default);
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
        RegistrarSubstituicaoNaBancaCommand comando = c.Comando with { Dados = c.Comando.Dados with { Motivo = "motivo\0sigiloso" } };
        comando.ToString().Should().NotContain(comando.Dados.Motivo);
        Result<Guid> resultado = await c.Servico.Handle(comando, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.MotivoInvalido);
        resultado.Error.ToString().Should().NotContain(comando.Dados.Motivo);
        await c.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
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
        resultado.Error.Message.Should().Contain((substituida ? c.Comando.SubstituidaId : c.Comando.Substituta.DesignacaoId).ToString());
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
            s.DesignacaoSubstituidaId == c.Comando.SubstituidaId && s.DesignacaoSubstitutaId == c.Comando.Substituta.DesignacaoId));
    }

    [Fact]
    public async Task Registrar_SubstitutaTitularEmBancaParalela_RecusaSemCifrarNemGravar()
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true);
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo);
        resultado.Errors[0].Error.Message.Should().NotContain(c.OutraBanca.ToString());
        await c.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Registrar_SubstitutaSemOutraAtuacao_LeAConfiguracaoSoParaBloquearENaoLeHorarios()
    {
        Cenario c = new(comSuplente: true);
        (await c.Registrar()).IsSuccess.Should().BeTrue();
        await c.Processos.ReceivedWithAnyArgs(1).ObterVersaoAtualAsync(default, default);
        await c.Cadastros.DidNotReceiveWithAnyArgs().ListarParaLeituraAsync(default, default!, default);
    }

    /// <summary>A banca trabalha das 8h às 12h da data da substituição, que é futura.</summary>
    [Theory(DisplayName = "A substituição futura é aceita quando os horários das bancas não coincidem, nas duas formas de informar a substituta")]
    [InlineData(false, 12, true)]
    [InlineData(false, 11, false)]
    [InlineData(true, 12, true)]
    [InlineData(true, 11, false)]
    public async Task Registrar_SubstitutaEmBancaParalela_ConfereOsHorarios(bool daPortaria, int inicioDaOutra, bool aceita)
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true, suplentesDeclarados: 2);
        DateTimeOffset dia = c.Comando.Dados.Inicio.AddHours(20);
        c.Cadastros.Devolver((c.Comando.BancaId, dia.AddHours(8), dia.AddHours(12)), (c.OutraBanca, dia.AddHours(inicioDaOutra), dia.AddHours(16)));
        c.Comando = (daPortaria ? c.ComSuplenteDaPortaria(c.Comando.SubstituidaId, "outra") : c.Comando) with
        {
            Dados = c.Comando.Dados with { Inicio = dia, Fim = dia.AddHours(24) },
        };

        (await c.Registrar()).Errors.Select(e => e.Error.Code).Should().Equal(aceita ? [] : [ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo]);
        await c.Repositorio.Received(1).TravarParaEncaminharAsync(c.Comando.ProcessoId,
            Arg.Is<IReadOnlyCollection<Guid>>(b => b.SequenceEqual(new[] { c.Comando.BancaId, c.OutraBanca })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_RecusasDeTodasAsConferencias_AcumulaNaOrdemDeEntrada()
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true);
        DesignacaoNaBanca suplente = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca titular = c.Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante);
        c.Compor(suplente, titular);
        c.Comando = c.Comando with { SubstituidaId = suplente.Id, Substituta = new(titular.Id, null), Dados = c.Comando.Dados with { Motivo = "motivo\0sigiloso" } };
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular,
            ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente, ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo,
            ComposicaoDaBancaErrorCodes.MotivoInvalido);
    }

    [Fact]
    public async Task Registrar_BancaInexistenteComPedidoMalformado_DevolveOMesmoNaoEncontradoDoPedidoBemFormado()
    {
        Cenario c = new(comSuplente: true);
        c.Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default).ReturnsForAnyArgs((ComposicaoDaBanca?)null);
        Result<Guid> bemFormado = await c.Registrar();
        c.Comando = c.Comando with { Substituta = new(null, null) };
        Result<Guid> malformado = await c.Registrar();
        malformado.Errors.Select(e => e.Error.Code).Should().Equal(bemFormado.Errors.Select(e => e.Error.Code))
            .And.Equal(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_FormasAmbiguas_ComunicaEscolhaSemIdInexistente(bool ambas)
    {
        Cenario c = new(comSuplente: true);
        SubstitutaIndicada forma = ambas ? new(c.Comando.Substituta.DesignacaoId, Guid.NewGuid()) : new(null, null);
        c.Comando = c.Comando with { Substituta = forma, Dados = c.Comando.Dados with { Fim = c.Comando.Dados.Inicio } };
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.FormaDaSubstitutaInvalida,
            ComposicaoDaBancaErrorCodes.PeriodoDaSubstituicaoInvalido);
        resultado.Errors[0].Error.Message.Should().Be("Informe exatamente uma forma de substituta: designação existente ou suplente da portaria.");
    }

    [Fact]
    public async Task Registrar_PedidoSemFormaDeSubstituta_AcumulaComOMotivoInvalido()
    {
        Cenario c = new(comSuplente: true);
        c.Comando = c.Comando with { Substituta = new(null, null), Dados = c.Comando.Dados with { Motivo = "motivo\0reservado" } };
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.FormaDaSubstitutaInvalida, ComposicaoDaBancaErrorCodes.MotivoInvalido);
        resultado.Errors[0].Error.Message.Should().NotContain(Guid.Empty.ToString()).And.Contain("exatamente uma");
        resultado.Errors[0].Field.Should().Be("designacaoSubstitutaId");
    }

    [Fact]
    public async Task Registrar_PedidoComAsDuasFormasDeSubstituta_Recusa()
    {
        Cenario c = new(comSuplente: true);
        c.Comando = c.Comando with { Substituta = c.Comando.Substituta with { PessoaDaPortariaId = Guid.NewGuid() } };
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.FormaDaSubstitutaInvalida);
        resultado.Errors[0].Error.Message.Should().NotContain(Guid.Empty.ToString()).And.Contain("exatamente uma");
    }

    [Fact]
    public async Task Registrar_SuplenteDaPortariaComTermoRecusadoESubstituidaQueNaoETitular_SaiemJuntasComOExcessoEAParalela()
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true);
        DesignacaoNaBanca naoTitular = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        c.Compor(naoTitular);
        c.Comando = c.ComSuplenteDaPortaria(naoTitular.Id, "outra", SituacaoDoArquivoDoCandidato.Recusado);
        (await c.Registrar()).Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.TermoRecusado,
            ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado, ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular,
            ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Registrar_SuplenteDaPortariaQueJaEstaNaComposicao_AindaSaemAsRecusasIndependentes()
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true);
        DesignacaoNaBanca naoTitular = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        c.Compor(naoTitular);
        c.Comando = c.ComSuplenteDaPortaria(naoTitular.Id, "conta", SituacaoDoArquivoDoCandidato.EmVerificacao);
        (await c.Registrar()).Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.TermoEmVerificacao,
            ComposicaoDaBancaErrorCodes.PessoaRepetidaNaComposicao, ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado,
            ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular, ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo);
    }

    [Fact]
    public async Task Registrar_SuplenteJaNaComposicaoComPresidenciaSubstituidaEPeriodoForaDaVigencia_SaemAsTresRecusasJuntas()
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: false);
        DesignacaoNaBanca presidencia = c.Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia);
        c.Compor(presidencia);
        c.Comando = c.ComSuplenteDaPortaria(presidencia.Id, "conta") with { Dados = c.Comando.Dados with { Fim = DateTimeOffset.UtcNow.AddDays(30) } };
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.PessoaRepetidaNaComposicao,
            ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado, ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice,
            ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo);
        resultado.Errors.Single(e => e.Error.Code == ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice).Error.Message.Should().Be("A substituta indicada não é a vice-presidência vigente.");
    }

    [Fact]
    public async Task Registrar_PresidenciaComNovoSuplente_RecusaViceSemIdProvisorio()
    {
        Cenario c = new();
        c.Comando = c.ComSuplenteDaPortaria(c.Comando.SubstituidaId, "outra");
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.ConfiguracaoNaoPublicada,
            ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice);
        resultado.Errors[1].Error.Message.Should().Be("A substituta indicada não é a vice-presidência vigente.");
    }

    [Fact]
    public async Task Registrar_PresidenciaComSuplenteExistente_RecusaViceComIdDaSubstituta()
    {
        Cenario c = new();
        DesignacaoNaBanca presidencia = c.Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca suplente = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        c.Compor(presidencia, suplente);
        c.Comando = c.Comando with { SubstituidaId = presidencia.Id, Substituta = new(suplente.Id, null) };
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice);
        resultado.Errors[0].Error.Message.Should().Contain(suplente.Id.ToString()).And.NotContain(presidencia.Id.ToString());
    }

    [Fact]
    public async Task Registrar_SuplenteDaPortariaSemConfiguracaoPublicada_NaoConfereDeclaradoNemParalelasMasConfereASubstituida()
    {
        Cenario c = new(comSuplente: true);
        DesignacaoNaBanca naoTitular = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        c.Compor(naoTitular);
        c.Comando = c.ComSuplenteDaPortaria(naoTitular.Id, "outra");
        (await c.Registrar()).Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.ConfiguracaoNaoPublicada,
            ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(36, ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado)]
    public async Task Registrar_NovoSuplenteComOAnteriorNaComposicao_SoRecusaQuandoOsPeriodosSeCruzam(int horasDoFimDoAnterior, params string[] recusas)
    {
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true, suplentesDeclarados: 1);
        c.Atuacoes.ObterEmOutrasBancasAsync(default, default, default!, default!, default).ReturnsForAnyArgs([]);
        DesignacaoNaBanca titular = c.Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca anterior = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, horasDoFimDoAnterior);
        c.Compor(titular, anterior);
        c.Comando = c.ComSuplenteDaPortaria(titular.Id, "outra") with
        {
            Dados = c.Comando.Dados with { Inicio = c.Comando.Dados.Inicio.AddHours(24), Fim = c.Comando.Dados.Fim.AddHours(23) },
        };

        Result<Guid> resultado = await c.Registrar();

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(recusas);
    }

    [Fact]
    public async Task Registrar_SubstitutaExistenteComTermoEmVerificacao_Recusa()
    {
        Cenario c = new(comSuplente: true);
        DesignacaoNaBanca titular = c.Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca suplente = c.CriarComTermo(SituacaoDoArquivoDoCandidato.EmVerificacao);
        c.Compor(titular, suplente);
        c.Comando = c.Comando with { SubstituidaId = titular.Id, Substituta = new(suplente.Id, null) };

        Result<Guid> resultado = await c.Registrar();

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(PortariaErrorCodes.TermoEmVerificacao);
        resultado.Errors[0].Field.Should().Be("designacaoSubstitutaId");
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Registrar_PessoaQueNaoConstaEmPortaria_Recusa()
    {
        Cenario c = new(comSuplente: true);
        c.Comando = c.Comando with { Substituta = new(null, Guid.NewGuid()) };

        Result<Guid> resultado = await c.Registrar();

        resultado.Errors.Select(e => e.Error.Code).Should().Contain(PortariaErrorCodes.PessoaNaoEncontrada);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private sealed class Cenario
    {
        private readonly Guid _processo = Guid.NewGuid();
        private readonly Guid _fase = Guid.NewGuid();
        private readonly Guid _banca;
        private readonly DateTimeOffset _agora = DateTimeOffset.UtcNow;
        private readonly IUnidadeDasBancasNaVersaoVigente _fases = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        private readonly IUserContext _usuario = Substitute.For<IUserContext>();
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public ICifradorDeTextoSensivel Cifrador { get; } = Substitute.For<ICifradorDeTextoSensivel>();
        public IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
        public IAtuacoesDaPessoaNasBancas Atuacoes { get; } = Substitute.For<IAtuacoesDaPessoaNasBancas>();
        public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
        public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
        public ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();
        public Guid OutraBanca { get; private set; }
        public RegistrarSubstituicaoNaBancaCommand Comando { get; set; }
        public IInscricaoDoSujeitoNoProcesso Inscricoes { get; } = Substitute.For<IInscricaoDoSujeitoNoProcesso>();
        public RegistroDaSubstituicaoNaBancaHandler Servico { get; }
        public PortariasDeTeste Portarias { get; } = new();
        private Guid _portariaDasDesignadas;
        private IReadOnlyList<Guid> _analises = [Guid.NewGuid()];

        public Cenario(Guid? banca = null, bool comSuplente = false)
        {
            _banca = banca ?? Guid.NewGuid();
            DesignacaoNaBanca substituida = Criar(TitularidadeNaBanca.Titular, comSuplente ? FuncaoNaBanca.Integrante : FuncaoNaBanca.Presidencia);
            DesignacaoNaBanca substituta = comSuplente ? Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante) :
                Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.VicePresidencia);
            Comando = new(_processo, _fase, null, _banca, substituida.Id, new(substituta.Id, null), new(_agora, _agora.AddDays(1), "motivo reservado"));
            _fases.DaFaseAsync(_processo, _fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(_fase, Guid.NewGuid()));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            Compor(substituida, substituta);
            Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(TextoSensivelCifrado.Reidratar([1]));
            Atuacoes.ObterEmOutrasBancasAsync(default, default, default!, default!, default).ReturnsForAnyArgs([]);
            Servico = MontarServico();
        }

        private RegistroDaSubstituicaoNaBancaHandler MontarServico()
        {
            _usuario.Issuer.Returns("emissor");
            _usuario.UserId.Returns("conta");
            AutoriaDoAto autoria = new(_usuario, TimeProvider.System);
            LeituraDaDesignacao leitura = new(Processos, Codecs, Inscricoes, Atuacoes, Cadastros);
            return new(AberturaDaComposicaoDeTeste.Montar(Acesso, _fases, Repositorio, Cadastros, leitura), Repositorio,
                new SubstituicaoComDesignacaoExistente(
                    new AtuacoesDaSubstitutaNasBancas(Atuacoes, leitura), Cifrador, autoria, Portarias.Escolhas),
                new SubstituicaoComSuplenteDaPortaria(leitura, autoria, Cifrador, Portarias.Escolhas), Unidade);
        }

        public static async Task<Cenario> ComBancaParaleraAsync(bool comSuplente, int suplentesDeclarados = 0)
        {
            ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU",
                [BancaComSuplentes(suplentesDeclarados)], out _);
            EnvelopeReidratado envelope = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);
            Guid[] bancas = [.. envelope.Configuracao.Cronograma.CronogramaFases.SelectMany(f => f.BancasRequeridas).Select(b => b.Id)];
            // A banca que o construtor do processo declara não admite suplente; a acrescentada admite os pedidos.
            (Guid composta, Guid outra) = suplentesDeclarados > 0 ? (bancas[1], bancas[0]) : (bancas[0], bancas[1]);
            Cenario cenario = new(composta, comSuplente) { OutraBanca = outra, _analises = bancas };
            VersaoConfiguracao? versao = await ApoioDoFormularioApresentado.MockComVersaoVigente(cenario._processo, "{}")
                .ObterVersaoAtualAsync(cenario._processo, CancellationToken.None);
            cenario.Processos.ObterVersaoAtualAsync(default, default).ReturnsForAnyArgs(versao);
            cenario.Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(envelope));
            cenario.Atuacoes.ObterEmOutrasBancasAsync(default, default, default!, default!, default).ReturnsForAnyArgs(
                [new AtuacaoDaPessoaEmBanca(outra, cenario._agora.AddDays(-1), null)]);
            return cenario;
        }

        private static BancaRequerida BancaComSuplentes(int suplentes) => BancaRequerida.Criar(ChaveLocal.Criar("homologacao_2").Value!,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), [], RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
                ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, suplentes, new(2, CriterioDeVotacao.MaioriaSimples.Codigo(),
                DesempateDaVotacao.VotoDaPresidencia.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), SemUnanimidade: null))).Value!);

        public void Compor(params DesignacaoNaBanca[] designacoes) =>
            Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(_processo, _fase, null, _banca, Arg.Any<CancellationToken>()).Returns(new ComposicaoDaBanca(_banca, designacoes, []));

        public DesignacaoNaBanca Criar(TitularidadeNaBanca titularidade, FuncaoNaBanca funcao, int horasAteOFim = 48)
        {
            PessoaDaBanca autora = new("emissor", "conta");
            DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, autora, titularidade, funcao, _agora.AddDays(-1), _agora.AddHours(horasAteOFim));
            designacao.Designar(PortariaDasDesignadas(), Guid.NewGuid(), autora, _agora.AddDays(-1));
            return designacao;
        }

        public DesignacaoNaBanca CriarComTermo(SituacaoDoArquivoDoCandidato situacao)
        {
            PortariaDeDesignacao portaria = Portarias.ComPessoa(_processo, "outra", _analises, situacao).Portaria;
            DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, new("emissor", "outra"), TitularidadeNaBanca.Suplente,
                FuncaoNaBanca.Integrante, _agora.AddDays(-1), _agora.AddHours(48));
            designacao.Designar(portaria.Id, Guid.NewGuid(), new("emissor", "conta"), _agora.AddDays(-1));
            return designacao;
        }

        public RegistrarSubstituicaoNaBancaCommand ComSuplenteDaPortaria(
            Guid substituida, string conta, SituacaoDoArquivoDoCandidato termo = SituacaoDoArquivoDoCandidato.Verificado)
        {
            Guid pessoa = Portarias.ComPessoa(_processo, conta, _analises, termo).Pessoa.Id;

            return Comando with { SubstituidaId = substituida, Substituta = new(null, pessoa) };
        }

        // Todas as designações do cenário são da mesma conta: uma portaria com o termo dela verificado basta.
        private Guid PortariaDasDesignadas()
        {
            if (_portariaDasDesignadas == Guid.Empty)
            {
                _portariaDasDesignadas = Portarias.ComPessoa(_processo, "conta", _analises).Portaria.Id;
            }

            return _portariaDasDesignadas;
        }

        public Task<Result<Guid>> Registrar() => Servico.Handle(Comando, CancellationToken.None);
        public void FalharAoSalvar(string restricao) => Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23P01", constraintName: restricao)));
    }
}
