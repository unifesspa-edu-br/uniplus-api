namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A confirmação da composição (UNI-REQ-0276 e UNI-REQ-0477; Emenda 13 da ADR-0158): o acesso vem antes de qualquer leitura, as
/// recusas se acumulam na ordem da conferência e a portaria só é gravada sem nenhuma recusa.
/// </summary>
public sealed partial class ConfirmacaoDaComposicaoDaBancaTests
{
    [Fact]
    public async Task Confirmar_ComGravacao_PublicaBanca()
    {
        Cenario c = await Cenario.CriarAsync();
        (Result resultado, IEnumerable<object> mensagens) = await c.ConfirmarComMensagens();
        resultado.IsSuccess.Should().BeTrue();
        RefazerConvitesDasBancas pedido = mensagens.Should().ContainSingle().Which.Should().BeOfType<RefazerConvitesDasBancas>().Which;
        pedido.ProcessoSeletivoId.Should().Be(c.Comando.ProcessoId);
        pedido.BancaIds.Should().Equal(c.Comando.BancaId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Confirmar_RecusaOuFalhaAoGravar_NaoPublica(bool recusa)
    {
        Cenario c = await Cenario.CriarAsync();
        if (recusa) c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        else c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new DbUpdateConcurrencyException());
        (Result resultado, IEnumerable<object> mensagens) = await c.ConfirmarComMensagens();
        resultado.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Confirmar_SemAcesso_NaoLeComposicaoConfiguracaoNemPessoas()
    {
        Cenario c = await Cenario.CriarAsync();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result resultado = await c.Confirmar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default);
        await c.Repositorio.DidNotReceiveWithAnyArgs().TravarParaEncaminharAsync(default, default!, default);
        await c.Processos.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
        await c.Inscricoes.DidNotReceiveWithAnyArgs().TemInscricaoEnviadaAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Confirmar_PermissaoDeDesignar_ConferidaNaUnidadeDaFase()
    {
        Cenario c = await Cenario.CriarAsync();
        (await c.Confirmar()).IsSuccess.Should().BeTrue();
        await c.Acesso.Received(1).ExigirAsync(PermissaoSelecao.BancasDesignar.Requisito,
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == c.UnidadeDaFase && r.ResourceId == c.Banca), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirmar_BancaInexistenteNoProcesso_DevolveOMesmoNaoEncontradoDoSemAlcance()
    {
        Cenario c = await Cenario.CriarAsync();
        c.Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default).ReturnsForAnyArgs((ComposicaoDaBanca?)null);
        (await c.Confirmar()).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Inscricoes.DidNotReceiveWithAnyArgs().TemInscricaoEnviadaAsync(default!, default!, default, default);
        await c.Atuacoes.DidNotReceiveWithAnyArgs().ObterTitularesEmOutrasBancasAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Confirmar_ComposicaoConforme_DesignaCadaLinhaPelaPortariaDela()
    {
        Cenario c = await Cenario.CriarAsync();
        (await c.Confirmar()).IsSuccess.Should().BeTrue();
        c.Linhas.Should().OnlyContain(l => l.PortariaId == c.PortariaId && l.VersaoConfiguracaoId == c.VersaoId && l.DesignadaEm == c.Agora);
        c.Linhas.Should().OnlyContain(l => l.DesignadaPorEmissor == "emissor" && l.DesignadaPorContaId == "conta");
        await c.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirmar_ComPortariasDistintas_DesignaCadaLinhaPelaEscolhaCorrespondente()
    {
        Cenario c = await Cenario.CriarAsync();
        Guid outraPortaria = Guid.NewGuid();
        c.Linhas[1].EscolhidaNaPortaria(outraPortaria);
        (await c.Confirmar()).IsSuccess.Should().BeTrue();
        c.Linhas[0].PortariaId.Should().Be(c.PortariaId);
        c.Linhas[1].PortariaId.Should().Be(outraPortaria);
        c.Linhas[2].PortariaId.Should().Be(c.PortariaId);
    }

    [Fact]
    public async Task Confirmar_ComUmaRecusa_NaoSalva()
    {
        Cenario c = await Cenario.CriarAsync(titulares: 2);
        (await c.Confirmar()).Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        c.Linhas.Should().OnlyContain(l => !l.FoiDesignada);
    }

    [Fact]
    public async Task Confirmar_RepetidaSemLinhaEmMontagem_RecusaSemDesignacaoEmMontagem()
    {
        Cenario c = await Cenario.CriarAsync();
        (await c.Confirmar()).IsSuccess.Should().BeTrue();
        (await c.Confirmar()).Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SemDesignacaoEmMontagem);
        await c.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirmar_SemVersaoPublicada_RecusaEstadoESemLinhas()
    {
        Cenario c = await Cenario.CriarAsync(comVersao: false, titulares: 0);
        (await c.Confirmar()).Errors.Select(e => e.Error.Code).Should().Equal(
            ComposicaoDaBancaErrorCodes.ConfiguracaoNaoPublicada, ComposicaoDaBancaErrorCodes.SemDesignacaoEmMontagem);
    }

    [Fact]
    public async Task Confirmar_TodasAsRecusas_AcumulaNaOrdemDaConferencia()
    {
        Cenario c = await Cenario.CriarAsync(titulares: 2, suplentes: 1, vices: 1, presidencia: false);
        c.Inscricoes.TemInscricaoEnviadaAsync(default!, "pessoa-1", default, default).ReturnsForAnyArgs(true);
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        (await c.Confirmar()).Errors.Select(e => e.Error.Code).Should().Equal(
            ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado, ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado,
            ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado, ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado,
            ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso,
            ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
    }

    [Fact]
    public async Task Confirmar_TitularQueSubstituiEmBancaParalelaNoPeriodoDaLinha_RecusaComOCodigoDeTitularParalelo()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa, inicioEmDias: 10, fimEmDias: 20);
        (await c.Confirmar()).Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
    }

    [Fact]
    public async Task Confirmar_SubstituicaoEmBancaParalelaQueTerminouAntesDaLinha_Aceita()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa, inicioEmDias: -30, fimEmDias: -1);
        (await c.Confirmar()).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "O titular de outra banca da mesma análise é aceito quando os horários das duas não coincidem")]
    [InlineData(12, true)]
    [InlineData(11, false)]
    public async Task Confirmar_TitularEmBancaParalela_ConfereOsHorarios(int inicioDaOutra, bool aceita)
    {
        Cenario c = await Cenario.CriarAsync();
        DateTimeOffset dia = c.Agora.AddDays(10);
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        c.Cadastros.Devolver((c.Banca, dia.AddHours(8), dia.AddHours(12)), (c.OutraBanca, dia.AddHours(inicioDaOutra), dia.AddHours(16)));
        (await c.Confirmar()).Errors.Select(e => e.Error.Code).Should().Equal(aceita ? [] : [ComposicaoDaBancaErrorCodes.TitularEmBancaParalela]);
        await c.Cadastros.Received(1).ListarParaLeituraAsync(c.Processo, Arg.Is<IReadOnlyCollection<Guid>>(b => b.SequenceEqual(new[] { c.Banca, c.OutraBanca })), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Todas as bancas da análise são bloqueadas numa só chamada, antes de ler designações e horários")]
    public async Task Confirmar_BloqueiaAsParalelasAntesDeLer()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        await c.Confirmar();
        Received.InOrder(() =>
        {
            _ = c.Processos.ObterVersaoAtualAsync(c.Processo, Arg.Any<CancellationToken>());
            _ = c.Repositorio.TravarParaEncaminharAsync(c.Processo, Arg.Is<IReadOnlyCollection<Guid>>(b => b.SequenceEqual(new[] { c.Banca, c.OutraBanca })), Arg.Any<CancellationToken>());
            _ = c.Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>());
            _ = c.Portarias.TravarParaConfirmarAsync(c.Processo, Arg.Is<IReadOnlyCollection<Guid>>(p => p.SequenceEqual(new[] { c.PortariaId })), Arg.Any<CancellationToken>());
            _ = c.Processos.ObterVersaoAtualAsync(c.Processo, Arg.Any<CancellationToken>());
            _ = c.Atuacoes.ObterTitularesEmOutrasBancasAsync(c.Processo, c.Banca, Arg.Any<IReadOnlyCollection<PessoaDaBanca>>(), Arg.Any<CancellationToken>());
            _ = c.Cadastros.ListarParaLeituraAsync(c.Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
        await c.Repositorio.ReceivedWithAnyArgs(1).TravarParaEncaminharAsync(default, default!, default);
    }

    [Fact]
    public async Task Confirmar_TitularEmBancaParalela_IndicaNomeSemIdentificadores()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        Result resultado = await c.Confirmar();
        resultado.Errors.Should().ContainSingle().Which.Error.Message.Should().Contain("Banca de homologação das inscrições").And.Contain("banca 2")
            .And.NotContain(c.OutraBanca.ToString()).And.NotContain("pessoa-").And.NotContain(c.Linhas[1].Id.ToString());
    }

    [Fact]
    public async Task Confirmar_AlteracaoConcorrenteDaBanca_DescartaERecusaComoConflito()
    {
        Cenario c = await Cenario.CriarAsync();
        c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new DbUpdateConcurrencyException());
        (await c.Confirmar()).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Theory]
    [InlineData("ex_designacoes_na_banca_pessoa_vigencia", ComposicaoDaBancaErrorCodes.PessoaRepetidaNaComposicao)]
    [InlineData("ex_designacoes_na_banca_presidencia_vigencia", ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado)]
    [InlineData("ex_designacoes_na_banca_vice_vigencia", ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado)]
    public async Task Confirmar_GravacaoSimultaneaRecusadaPeloBanco_VoltaComOCodigoDaRegraDoDominio(string restricao, string codigo)
    {
        Cenario c = await Cenario.CriarAsync();
        c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23P01", constraintName: restricao)));
        (await c.Confirmar()).Error!.Code.Should().Be(codigo);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Confirmar_FalhaDeGravacaoDesconhecida_PropagaExcecao()
    {
        Cenario c = await Cenario.CriarAsync();
        c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23P01", constraintName: "outra")));
        await Assert.ThrowsAsync<DbUpdateException>(() => c.Confirmar());
    }

    private sealed class Cenario
    {
        public Guid Processo { get; } = Guid.NewGuid();
        public Guid Fase { get; } = Guid.NewGuid();
        public Guid UnidadeDaFase { get; } = Guid.NewGuid();
        public Guid Banca { get; private set; }
        public Guid OutraBanca { get; private set; }
        public Guid VersaoId { get; private set; }
        public Guid PortariaId { get; } = Guid.NewGuid();
        public DateTimeOffset Agora { get; } = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        public List<DesignacaoNaBanca> Linhas { get; } = [];
        public ConfirmarComposicaoDaBancaCommand Comando { get; private set; } = null!;
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
        public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
        public IInscricaoDoSujeitoNoProcesso Inscricoes { get; } = Substitute.For<IInscricaoDoSujeitoNoProcesso>();
        public IAtuacoesDaPessoaNasBancas Atuacoes { get; } = Substitute.For<IAtuacoesDaPessoaNasBancas>();
        public ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();
        public IPortariaDeDesignacaoRepository Portarias { get; } = Substitute.For<IPortariaDeDesignacaoRepository>();
        public IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
        private ConfirmacaoDaComposicaoHandler Servico { get; set; } = null!;
        private LeituraDaDesignacao Leitura { get; set; } = null!;
        private IUnidadeDasBancasNaVersaoVigente Fases { get; set; } = null!;
        private int _pessoas;

        public async Task<Result> Confirmar() => (await Servico.Handle(Comando, CancellationToken.None)).Resposta;
        public Task<(Result Resposta, IEnumerable<object> Mensagens)> ConfirmarComMensagens() => Servico.Handle(Comando, CancellationToken.None);

        public async Task<string> NomeDaOutraBancaAsync()
        {
            BancasPublicadas publicadas = (await Leitura.BancasPublicadasAsync(Processo, CancellationToken.None)).Value!;
            AtuacaoEmBancaParalela.ContextoDosTitulares contexto = await Leitura.TitularesEmOutrasBancasAsync(Processo, publicadas, publicadas.Bancas.Buscar(Banca)!,
                [Linhas[1].Pessoa], CancellationToken.None);
            return contexto.Nomes[OutraBanca];
        }

        public async Task<Result<Guid>> Incluir(TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular, bool semInicio = false)
        {
            BancasPublicadas publicadas = (await Leitura.BancasPublicadasAsync(Processo, CancellationToken.None)).Value!;
            PortariasDeTeste portarias = new();
            Guid pessoa = portarias.ComPessoa(Processo, "pessoa-2", [publicadas.AnaliseDaBanca(Banca)]).Pessoa.Id;
            IncluirIntegranteNaComposicaoCommand comando = new(Processo, Fase, null, Banca, pessoa, titularidade,
                FuncaoNaBanca.Integrante, semInicio ? null : Agora, null);
            IntegrantesNaComposicaoHandler handler = new(AberturaDaComposicaoDeTeste.Montar(Acesso, Fases, Repositorio),
                Repositorio, Inscricoes, Leitura, portarias.Escolhas, Unidade);
            return await handler.Handle(comando, CancellationToken.None);
        }

        public static async Task<Cenario> CriarAsync(bool comVersao = true, int titulares = 3, int suplentes = 0, int vices = 0, bool presidencia = true)
        {
            Cenario c = new();
            await c.PrepararConfiguracaoAsync(comVersao);
            c.PrepararColaboradores();
            c.IncluirLinhas(titulares, suplentes, vices, presidencia);
            c.Repositorio.ObterParaAlterarComposicaoEmMontagemAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>())
                .Returns(new ComposicaoDaBanca(c.Banca, [], []));
            c.Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>()).Returns(new ComposicaoDaBanca(c.Banca, c.Linhas, []));
            return c;
        }

        public void ComTitularEmBancaParalela(PessoaDaBanca pessoa, int inicioEmDias = -30, int? fimEmDias = null) =>
            Atuacoes.ObterTitularesEmOutrasBancasAsync(default, default, default!, default).ReturnsForAnyArgs(
                [new AtuacaoDeTitularEmBanca(pessoa, new AtuacaoDaPessoaEmBanca(OutraBanca, Agora.AddDays(inicioEmDias), fimEmDias is null ? null : Agora.AddDays(fimEmDias.Value)))]);

        private async Task PrepararConfiguracaoAsync(bool comVersao)
        {
            ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU",
                [BancasDeTeste.DaFase(TipoDeBanca.HomologacaoDasInscricoes, ChaveLocal.Criar("homologacao_2").Value!)], out _);
            EnvelopeReidratado envelope = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);
            Guid[] bancas = [.. envelope.Configuracao.Cronograma.CronogramaFases.SelectMany(f => f.BancasRequeridas).Select(b => b.Id)];
            (Banca, OutraBanca) = (bancas[0], bancas[1]);
            VersaoConfiguracao? versao = await ApoioDoFormularioApresentado.MockComVersaoVigente(Processo, "{}").ObterVersaoAtualAsync(Processo, CancellationToken.None);
            VersaoId = versao!.Id;
            Processos.ObterVersaoAtualAsync(default, default).ReturnsForAnyArgs(comVersao ? versao : null);
            Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(envelope));
        }

        private void PrepararColaboradores()
        {
            IUserContext usuario = Substitute.For<IUserContext>();
            usuario.Issuer.Returns("emissor");
            usuario.UserId.Returns("conta");
            IUnidadeDasBancasNaVersaoVigente fases = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
            Fases = fases;
            fases.DaFaseAsync(Processo, Fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(Fase, UnidadeDaFase));
            Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
            Atuacoes.ObterTitularesEmOutrasBancasAsync(default, default, default!, default).ReturnsForAnyArgs([]);
            Comando = new(Processo, Fase, null, Banca);
            LeituraDaDesignacao leitura = new(Processos, Codecs, Inscricoes, Atuacoes, Cadastros);
            Leitura = leitura;
            Servico = new(AberturaDaComposicaoDeTeste.Montar(Acesso, fases, Repositorio, Cadastros, leitura), leitura,
                Portarias, new AutoriaDoAto(usuario, new RelogioFixo(Agora)), Unidade);
        }

        private void IncluirLinhas(int titulares, int suplentes, int vices, bool presidencia)
        {
            if (presidencia && titulares > 0) { Linhas.Add(Linha(TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia)); }
            Linhas.AddRange(Enumerable.Range(0, Math.Max(0, titulares - Linhas.Count - vices)).Select(_ => Linha(TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante)));
            Linhas.AddRange(Enumerable.Range(0, vices).Select(_ => Linha(TitularidadeNaBanca.Titular, FuncaoNaBanca.VicePresidencia)));
            Linhas.AddRange(Enumerable.Range(0, suplentes).Select(_ => Linha(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante)));
        }

        private DesignacaoNaBanca Linha(TitularidadeNaBanca titularidade, FuncaoNaBanca funcao)
        {
            DesignacaoNaBanca linha = DesignacaoNaBanca.Criar(Banca, new PessoaDaBanca("emissor", $"pessoa-{++_pessoas}"),
                titularidade, funcao, Agora.AddDays(-1), Agora.AddDays(100));
            linha.EscolhidaNaPortaria(PortariaId);
            return linha;
        }
    }
}
