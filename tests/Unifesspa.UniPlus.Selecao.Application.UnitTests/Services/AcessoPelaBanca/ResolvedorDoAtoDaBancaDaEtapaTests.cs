namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResolvedorDoAtoDaBancaDaEtapaTests
{
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly VersaoConfiguracao _versao;

    public ResolvedorDoAtoDaBancaDaEtapaTests()
    {
        _versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _processos.ObterVersaoVigenteAsync(_processoId, DivulgacaoDeTeste.DentroDoPeriodo, Arg.Any<CancellationToken>()).Returns(_versao);
    }

    [Fact]
    public async Task Resolver_BancaQueAvaliaPorAtoIndividual_ResolveOLugarNaVersaoVigente()
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar();
        ConfiguracaoPublicada configuracao = Vigente(banca);

        AtoAutorizadoDaBanca ato = (await ResolverAsync(configuracao, banca.Id))!;

        ato.VersaoConfiguracaoId.Should().Be(_versao.Id);
        ato.Vinculos.Should().BeEquivalentTo(new { FaseId = FaseDe(configuracao), EtapaId = (Guid?)EtapaDe(configuracao), BancaId = banca.Id });
        ato.Fase.Should().Be(new UnidadeDaFase(FaseDe(configuracao), UnidadesDeTeste.Ceps.OrigemId));
    }

    [Theory]
    [InlineData(TipoDeBanca.AnaliseDeRecursos)]
    [InlineData(TipoDeBanca.AnaliseDeRecursosDeSegundaInstancia)]
    [InlineData(TipoDeBanca.ImportacaoDasNotasDoInep)]
    [InlineData(TipoDeBanca.ImportacaoDeCandidatos)]
    public async Task Resolver_BancaDeOutroPapel_NaoTemAto(TipoDeBanca tipo)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo);

        (await ResolverAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    // A pré-análise recebe os convocados e não avalia o mérito: enquanto a pessoa ainda envia, ninguém dela registra parecer.
    [Fact]
    public async Task Resolver_BancaQueConfereEPedeReenvioPorAtoIndividual_NaoTemAto()
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.QueConfereEPedeReenvio();

        (await ResolverAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Fact]
    public async Task Resolver_BancaQueDecidePorVotacao_NaoTemAto()
    {
        BancaDaEtapa banca = BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista);

        (await ResolverAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Theory]
    [InlineData(ModoDeDeliberacao.AtoIndividual)]
    [InlineData(ModoDeDeliberacao.ColegiadaComVotacao)]
    public async Task ResolverParaALeitura_BancaQueAnalisa_ResolveOLugarNosDoisModos(ModoDeDeliberacao modo)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(modo: modo);
        ConfiguracaoPublicada configuracao = Vigente(banca);

        AtoAutorizadoDaBanca ato = (await ResolverParaALeituraAsync(configuracao, banca.Id))!;

        ato.DecidePorVotacao.Should().Be(modo == ModoDeDeliberacao.ColegiadaComVotacao);
        ato.Vinculos.Should().BeEquivalentTo(new { FaseId = FaseDe(configuracao), EtapaId = (Guid?)EtapaDe(configuracao), BancaId = banca.Id });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResolverParaAssumir_BancaDePreAnaliseOuDeAvaliacao_ResolveOLugarNaVersaoVigente(bool preAnalise)
    {
        BancaDaEtapa banca = preAnalise ? BancaDePreAnaliseDeTeste.Criar() : BancaQueAvaliaCadastrosDeTeste.Criar();
        ConfiguracaoPublicada configuracao = Vigente(banca);

        AtoAutorizadoDaBanca ato = (await ResolverParaAssumirAsync(configuracao, banca.Id))!;

        ato.VersaoConfiguracaoId.Should().Be(_versao.Id);
        ato.Vinculos.Should().BeEquivalentTo(new { FaseId = FaseDe(configuracao), EtapaId = (Guid?)EtapaDe(configuracao), BancaId = banca.Id });
    }

    [Fact]
    public async Task Resolver_BancaDePreAnalise_NaoTemAtoDeAtribuirNemDeDecidir()
    {
        BancaDaEtapa banca = BancaDePreAnaliseDeTeste.Criar();

        (await ResolverAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Theory]
    [InlineData(TipoDeBanca.AnaliseDeRecursos)]
    [InlineData(TipoDeBanca.AnaliseDeRecursosDeSegundaInstancia)]
    [InlineData(TipoDeBanca.ImportacaoDasNotasDoInep)]
    [InlineData(TipoDeBanca.ImportacaoDeCandidatos)]
    public async Task ResolverParaALeitura_BancaDeOutroPapelQueVota_NaoTemAto(TipoDeBanca tipo)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo, modo: ModoDeDeliberacao.ColegiadaComVotacao);

        (await ResolverParaALeituraAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Fact]
    public async Task ResolverParaALeitura_BancaDePreAnalise_ResolveOLugarSemVotacao()
    {
        BancaDaEtapa banca = BancaDePreAnaliseDeTeste.Criar();
        ConfiguracaoPublicada configuracao = Vigente(banca);

        AtoAutorizadoDaBanca ato = (await ResolverParaALeituraAsync(configuracao, banca.Id))!;

        ato.DecidePorVotacao.Should().BeFalse();
        ato.Vinculos.Should().BeEquivalentTo(new { FaseId = FaseDe(configuracao), EtapaId = (Guid?)EtapaDe(configuracao), BancaId = banca.Id });
    }

    [Fact(DisplayName = "A pré-análise que decide por votação não lê cadastros, porque só o ato individual existe nela")]
    public async Task ResolverParaALeitura_BancaDePreAnaliseQueVota_NaoTemAto()
    {
        BancaDaEtapa banca = BancaDePreAnaliseDeTeste.Criar(deliberacao: BancasDeTeste.Regra());

        (await ResolverParaALeituraAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Theory(DisplayName = "Votar, devolver e revelar o CPF são só da banca que analisa os cadastros, nos dois modos de decidir")]
    [InlineData(ModoDeDeliberacao.AtoIndividual)]
    [InlineData(ModoDeDeliberacao.ColegiadaComVotacao)]
    public async Task ResolverParaAAnalise_BancaQueAnalisa_ResolveOLugar(ModoDeDeliberacao modo)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(modo: modo);

        AtoAutorizadoDaBanca? ato = await ResolverParaAAnaliseAsync(Vigente(banca), banca.Id);

        ato!.Vinculos.BancaId.Should().Be(banca.Id);
    }

    [Fact]
    public async Task ResolverParaAAnalise_BancaDePreAnalise_NaoTemAto()
    {
        BancaDaEtapa banca = BancaDePreAnaliseDeTeste.Criar();

        (await ResolverParaAAnaliseAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Fact]
    public async Task ResolverParaALeitura_BancaDaFase_NaoTemAto()
    {
        ConfiguracaoPublicada configuracao = Vigente(BancaQueAvaliaCadastrosDeTeste.Criar(modo: ModoDeDeliberacao.ColegiadaComVotacao));

        (await ResolverParaALeituraAsync(configuracao, configuracao.Cronograma.CronogramaFases.Single().BancasRequeridas.Single().Id)).Should().BeNull();
    }

    [Theory]
    [InlineData(TipoDeBanca.AnaliseDeRecursos)]
    [InlineData(TipoDeBanca.AnaliseDeRecursosDeSegundaInstancia)]
    [InlineData(TipoDeBanca.ImportacaoDasNotasDoInep)]
    [InlineData(TipoDeBanca.ImportacaoDeCandidatos)]
    public async Task ResolverParaAssumir_BancaDeOutroPapel_NaoTemAto(TipoDeBanca tipo)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo);

        (await ResolverParaAssumirAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResolverParaAssumir_BancaQueDecidePorVotacao_NaoTemAto(bool preAnalise)
    {
        BancaDaEtapa banca = preAnalise
            ? BancaDePreAnaliseDeTeste.Criar(deliberacao: BancasDeTeste.Regra()) : BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista);

        (await ResolverParaAssumirAsync(Vigente(banca), banca.Id)).Should().BeNull();
    }

    [Fact]
    public async Task Resolver_BancaDaFase_NaoTemAto()
    {
        ConfiguracaoPublicada configuracao = Vigente(BancaQueAvaliaCadastrosDeTeste.Criar());

        (await ResolverAsync(configuracao, configuracao.Cronograma.CronogramaFases.Single().BancasRequeridas.Single().Id)).Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Resolver_FaseOuEtapaDeOutroLugar_NaoTemAto(bool outraFase)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar();
        ConfiguracaoPublicada configuracao = Vigente(banca);

        AtoAutorizadoDaBanca? ato = await Resolvedor().ResolverAsync(_processoId, outraFase ? Guid.CreateVersion7() : FaseDe(configuracao),
            outraFase ? EtapaDe(configuracao) : Guid.CreateVersion7(), banca.Id, CancellationToken.None);

        ato.Should().BeNull();
    }

    [Fact]
    public async Task Resolver_ProcessoSemVersaoVigente_NaoTemAto()
    {
        AtoAutorizadoDaBanca? ato = await Resolvedor().ResolverAsync(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), CancellationToken.None);

        ato.Should().BeNull();
    }

    [Fact]
    public async Task Resolver_ConfiguracaoVigenteIlegivel_InterrompeComoErro()
    {
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(_versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "Ilegível.")));

        Func<Task> resolver = () => Resolvedor().ResolverAsync(
            _processoId, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), CancellationToken.None);

        await resolver.Should().ThrowAsync<InvalidOperationException>();
    }

    private ResolvedorDoAtoDaBancaDaEtapa Resolvedor() => new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), DivulgacaoDeTeste.Relogio);

    private Task<AtoAutorizadoDaBanca?> ResolverAsync(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        Resolvedor().ResolverAsync(_processoId, FaseDe(configuracao), EtapaDe(configuracao), bancaId, CancellationToken.None);

    private Task<AtoAutorizadoDaBanca?> ResolverParaALeituraAsync(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        Resolvedor().ResolverParaALeituraAsync(_processoId, FaseDe(configuracao), EtapaDe(configuracao), bancaId, CancellationToken.None);

    private Task<AtoAutorizadoDaBanca?> ResolverParaAAnaliseAsync(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        Resolvedor().ResolverParaAAnaliseAsync(_processoId, FaseDe(configuracao), EtapaDe(configuracao), bancaId, CancellationToken.None);

    private Task<AtoAutorizadoDaBanca?> ResolverParaAssumirAsync(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        Resolvedor().ResolverParaAssumirAsync(_processoId, FaseDe(configuracao), EtapaDe(configuracao), bancaId, CancellationToken.None);

    private ConfiguracaoPublicada Vigente(BancaDaEtapa banca)
    {
        ConfiguracaoPublicada configuracao = BancaQueAvaliaCadastrosDeTeste.Configuracao(banca);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, _versao, configuracao);
        return configuracao;
    }

    private static Guid FaseDe(ConfiguracaoPublicada configuracao) => configuracao.Cronograma.CronogramaFases.Single().Id;

    private static Guid EtapaDe(ConfiguracaoPublicada configuracao) => configuracao.Avaliacao.Etapas.Single().Id;
}
