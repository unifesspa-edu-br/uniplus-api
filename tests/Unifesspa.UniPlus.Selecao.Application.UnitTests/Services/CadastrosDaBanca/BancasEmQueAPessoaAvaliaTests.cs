namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

public sealed class BancasEmQueAPessoaAvaliaTests
{
    private static readonly PessoaDaBanca Pessoa = new("emissor-de-teste", "avaliadora");
    private static readonly DateTimeOffset Agora = DivulgacaoDeTeste.DentroDoPeriodo;

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private readonly BancaDaEtapa _banca = BancaQueAvaliaCadastrosDeTeste.Criar();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_PessoaEmExercicioComPermissao_TrazABancaEDizSeAConduz(bool conduz)
    {
        ConfiguracaoPublicada configuracao = Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));
        Designar(_banca);

        IReadOnlyList<BancaDeAvaliacaoDto> bancas = await ConsultarAsync(conduz
            ? Acesso(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConduzir) : Acesso(PermissaoSelecao.AvaliacoesAvaliar));

        bancas.Should().Equal(new BancaDeAvaliacaoDto(configuracao.Cronograma.CronogramaFases.Single().Id,
            configuracao.Avaliacao.Etapas.Single().Id, _banca.Id, "Banca de entrevista 1", conduz, "AVALIA_O_MERITO", "ATO_INDIVIDUAL"));
    }

    [Theory(DisplayName = "A banca que a unidade cadastrou aparece com o nome dela e, sem nome, com a posição entre as do tipo")]
    [InlineData("Banca da tarde", "Banca da tarde")]
    [InlineData(null, "Banca de entrevista 2")]
    public async Task Consultar_BancaCadastrada_TrazONomeDela(string? nome, string esperado)
    {
        Guid cadastrada = Guid.CreateVersion7();
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));
        _processos.ListarBancasNoCadastroDaUnidadeAsync(_processoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(_banca.Id, null, "Banca da manhã"), new(cadastrada, _banca.Id, nome)]);
        Designar(_banca.Id);
        Designar(cadastrada);

        IReadOnlyList<BancaDeAvaliacaoDto> bancas = await ConsultarAsync(Acesso(PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(cadastrada));

        bancas.Select(static banca => (banca.BancaId, banca.Nome)).Should().Equal((_banca.Id, "Banca da manhã"), (cadastrada, esperado));
    }

    [Fact]
    public async Task Consultar_SemDesignacaoNaBanca_VemVazia()
    {
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));

        (await ConsultarAsync(new("avaliadora", PermissaoSelecao.AvaliacoesAvaliar))).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task Consultar_DesignacaoComFim_SoTrazABancaAntesDoFim(int minutosAteOFim, bool traz)
    {
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));
        Designar(_banca, fim: Agora.AddMinutes(minutosAteOFim));

        (await ConsultarAsync(Acesso(PermissaoSelecao.AvaliacoesAvaliar))).Should().HaveCount(traz ? 1 : 0);
    }

    [Fact]
    public async Task Consultar_SoComAPermissaoDeConduzir_VemVazia()
    {
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));
        Designar(_banca);

        (await ConsultarAsync(Acesso(PermissaoSelecao.AvaliacoesConduzir))).Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_SoComAPermissaoDeConduzirNaBancaQueVota_TrazABanca()
    {
        BancaDaEtapa votacao = BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao);
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(votacao));
        Designar(votacao);

        IReadOnlyList<BancaDeAvaliacaoDto> bancas = await ConsultarAsync(Acesso(PermissaoSelecao.AvaliacoesConduzir).DesignadaA(votacao.Id));

        bancas.Should().ContainSingle().Which.Should().BeEquivalentTo(new { BancaId = votacao.Id, PodeConduzir = true });
    }

    [Fact]
    public async Task Consultar_BancaDePreAnalise_TrazABancaComOPapelDela()
    {
        BancaDaEtapa preAnalise = BancaDePreAnaliseDeTeste.Criar();
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(preAnalise));
        Designar(preAnalise);

        IReadOnlyList<BancaDeAvaliacaoDto> bancas = await ConsultarAsync(
            Acesso(PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(preAnalise.Id));

        bancas.Select(static banca => (banca.BancaId, banca.Papel)).Should().Equal((preAnalise.Id, "CONFERE_E_PEDE_REENVIO"));
    }

    [Fact]
    public async Task Consultar_BancaQueVota_EntraEAsQueNaoAnalisamFicamDeFora()
    {
        BancaDaEtapa votacao = BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao);
        BancaDaEtapa recursos = BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDeRecursos);
        ConfiguracaoPublicada configuracao = Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(votacao, _banca, recursos));
        BancaRequerida daFase = configuracao.Cronograma.CronogramaFases.Single().BancasRequeridas.Single();
        Designar(votacao);
        Designar(recursos);
        Designar(_banca);

        IReadOnlyList<BancaDeAvaliacaoDto> bancas = await ConsultarAsync(
            Acesso(PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(votacao.Id).DesignadaA(recursos.Id).DesignadaA(daFase.Id));

        bancas.Select(static banca => (banca.BancaId, banca.ModoDeDeliberacao)).Should().BeEquivalentTo(
            [(votacao.Id, "COLEGIADA_COM_VOTACAO"), (_banca.Id, "ATO_INDIVIDUAL")]);
    }

    [Fact]
    public async Task Consultar_BancasEmDuasFases_VemNaOrdemDasFases()
    {
        BancaDaEtapa outra = NaSegundaFase();

        IReadOnlyList<BancaDeAvaliacaoDto> bancas = await ConsultarAsync(Acesso(PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(outra.Id));

        bancas.Select(static banca => banca.BancaId).Should().Equal(_banca.Id, outra.Id);
    }

    [Fact]
    public async Task Consultar_PermissaoSoNaUnidadeDeUmaFase_NaoTrazABancaDaOutra()
    {
        BancaDaEtapa outra = NaSegundaFase();

        IReadOnlyList<BancaDeAvaliacaoDto> bancas = await ConsultarAsync(Acesso(PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(outra.Id)
            .NaUnidade(PermissaoSelecao.AvaliacoesAvaliar, UnidadesDeTeste.Cga.OrigemId));

        bancas.Select(static banca => banca.BancaId).Should().Equal(outra.Id);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    public async Task Consultar_PessoaInscritaNoProcessoOuSemOTermo_VemVazia(ResultadoDoAcesso recusa)
    {
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));
        Designar(_banca);

        (await ConsultarAsync(AcessoQueResponde(recusa))).Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_IdentidadeIncompleta_RecusaAConsulta()
    {
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));

        Result<IReadOnlyList<BancaDeAvaliacaoDto>> resultado = await Consulta(AcessoQueResponde(ResultadoDoAcesso.IdentidadeIncompleta))
            .ConsultarAsync(_processoId, CancellationToken.None);

        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentidadeIncompleta);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_SemConfiguracaoVigente_VemVaziaOuRecusaOProcessoInexistente(bool existe)
    {
        _processos.ObterVersaoVigenteAsync(_processoId, Agora, Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(existe);

        Result<IReadOnlyList<BancaDeAvaliacaoDto>> resultado = await Consulta(Acesso(PermissaoSelecao.AvaliacoesAvaliar))
            .ConsultarAsync(_processoId, CancellationToken.None);

        resultado.Error.Should().Be(existe ? null : AcessoAoProcesso.NaoEncontrado());
        if (existe) resultado.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_BancaPermitida_NaoRegistraAcesso()
    {
        Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));
        Designar(_banca);
        DecisoesDeAcessoDeTeste acesso = Acesso(PermissaoSelecao.AvaliacoesAvaliar);

        await ConsultarAsync(acesso);

        await acesso.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        await acesso.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    /// <summary>Acrescenta uma banca que avalia noutra fase, posterior e de outra unidade, e a declara antes da primeira.</summary>
    private BancaDaEtapa NaSegundaFase()
    {
        const string segunda = "SEGUNDA_ANALISE";
        BancaDaEtapa outra = BancaQueAvaliaCadastrosDeTeste.Criar();
        FaseCronograma[] fases =
        [
            FaseQueConfirmaOInep(segunda, 2, 2026, [BancaDeHomologacao("banca_da_segunda_fase")], unidade: UnidadesDeTeste.Cga),
            FaseSemHomologacao(BancaQueAvaliaCadastrosDeTeste.Fase, BancaDeHomologacao("banca_da_fase")),
        ];
        Vigente(Configuracao(fases, Etapa("outra", "ENTREVISTA", notaDeOrigemNoEnem: false, segunda, [outra]),
            Etapa("entrevista", "ENTREVISTA", notaDeOrigemNoEnem: false, BancaQueAvaliaCadastrosDeTeste.Fase, [_banca])));
        Designar(outra);
        Designar(_banca);
        return outra;
    }

    private DecisoesDeAcessoDeTeste Acesso(params PermissaoSelecao[] permissoes) =>
        new DecisoesDeAcessoDeTeste("avaliadora", permissoes).DesignadaA(_banca.Id);

    private DecisoesDeAcessoDeTeste AcessoQueResponde(ResultadoDoAcesso resultado)
    {
        DecisoesDeAcessoDeTeste acesso = Acesso(PermissaoSelecao.AvaliacoesAvaliar);
        acesso.Verificador.PodeAsync(PermissaoSelecao.AvaliacoesAvaliar.Requisito).ReturnsForAnyArgs(resultado);
        return acesso;
    }

    private ConfiguracaoPublicada Vigente(ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
        _processos.ObterVersaoVigenteAsync(_processoId, Agora, Arg.Any<CancellationToken>()).Returns(versao);
        return configuracao;
    }

    private void Designar(BancaDaEtapa banca, DateTimeOffset? fim = null) => Designar(banca.Id, fim);

    private void Designar(Guid bancaId, DateTimeOffset? fim = null)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(
            bancaId, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Agora.AddDays(-1), fim);
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Pessoa, Agora.AddDays(-1));
        _designacoes.ObterEmExercicioAsync(bancaId, Pessoa, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(chamada => designacao.VigenteEm(chamada.Arg<DateTimeOffset>()) ? designacao : null);
    }

    private async Task<IReadOnlyList<BancaDeAvaliacaoDto>> ConsultarAsync(DecisoesDeAcessoDeTeste acesso) =>
        (await Consulta(acesso).ConsultarAsync(_processoId, CancellationToken.None)).Value!;

    private BancasEmQueAPessoaAvalia Consulta(DecisoesDeAcessoDeTeste acesso)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(Pessoa.Emissor);
        usuario.UserId.Returns(Pessoa.ContaId);
        return new(new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), DivulgacaoDeTeste.Relogio),
            new(acesso.Verificador, _designacoes, new AutoriaDoAto(usuario, DivulgacaoDeTeste.Relogio)), acesso.Verificador);
    }
}
