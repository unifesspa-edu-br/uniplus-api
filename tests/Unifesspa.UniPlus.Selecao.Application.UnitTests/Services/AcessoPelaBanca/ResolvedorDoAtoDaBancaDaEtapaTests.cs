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

    [Fact]
    public async Task Resolver_BancaQueDecidePorVotacao_NaoTemAto()
    {
        BancaDaEtapa banca = BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista);

        (await ResolverAsync(Vigente(banca), banca.Id)).Should().BeNull();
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
