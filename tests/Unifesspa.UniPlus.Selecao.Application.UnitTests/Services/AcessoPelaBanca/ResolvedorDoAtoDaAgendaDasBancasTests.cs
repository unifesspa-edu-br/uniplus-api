namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A banca de etapa com sessões na versão vigente: o ato que a rota resolve e o que as capacidades dizem dela.</summary>
public sealed class ResolvedorDoAtoDaAgendaDasBancasTests
{
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly BancaDaEtapa _banca = BancaQueAvaliaCadastrosDeTeste.Criar();
    private readonly ICadastrosDaBancaReader _cadastros = Substitute.For<ICadastrosDaBancaReader>();

    private readonly ICadastroDaBancaRepository _encerramentos = Substitute.For<ICadastroDaBancaRepository>();

    public ResolvedorDoAtoDaAgendaDasBancasTests()
    {
        _cadastros.ListarVersoesDasChamadasAsync(default, default).ReturnsForAnyArgs(Array.Empty<Guid>());
        _encerramentos.ListarEncerradasAsync(default, default!, default).ReturnsForAnyArgs(new HashSet<Guid>());
    }

    [Fact]
    public async Task ResolverAsync_LugarDaBanca_ResolveSoNoLugarDela()
    {
        ConfiguracaoPublicada configuracao = Publicar(comForma: false);
        (Guid fase, Guid etapa) = (configuracao.Cronograma.CronogramaFases.Single().Id, configuracao.Avaliacao.Etapas.Single().Id);

        (await Resolvedor().ResolverAsync(_processoId, fase, etapa, _banca.Id, CancellationToken.None))!.Vinculos.BancaId.Should().Be(_banca.Id);
        (await Resolvedor().ResolverAsync(_processoId, fase, Guid.CreateVersion7(), _banca.Id, CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task ResolverAsync_ProcessoInexistente_NaoResolve() =>
        (await Resolvedor().ResolverAsync(_processoId, Guid.CreateVersion7(), Guid.CreateVersion7(), _banca.Id, CancellationToken.None)).Should().BeNull();

    [Theory(DisplayName = "A banca aparece com ao menos uma das permissões, e cada uma diz só o que permite")]
    [InlineData(false, true, true, false, true)]
    [InlineData(false, true, false, true, true)]
    [InlineData(false, false, true, false, false)]
    [InlineData(true, false, false, false, true)]
    [InlineData(true, false, true, false, true)]
    [InlineData(true, true, true, true, true)]
    public async Task ConsultarAsync_ComAlgumaPermissao_DizOQueAPessoaPode(bool conduz, bool agenda, bool consulta, bool indica, bool podeAgendar)
    {
        ConfiguracaoPublicada configuracao = Publicar(comForma: true);
        DecisoesDeAcessoDeTeste acesso = new DecisoesDeAcessoDeTeste("servidora", [.. Permissoes(conduz, agenda, consulta), .. indica ? [PermissaoSelecao.BancasIndicar] : Array.Empty<PermissaoSelecao>()]).DesignadaA(_banca.Id);

        BancaComSessoesDto banca = (await ConsultarAsync(acesso.Verificador)).Value!.Single();

        (banca.FaseId, banca.EtapaId, banca.BancaId).Should().Be(
            (configuracao.Cronograma.CronogramaFases.Single().Id, configuracao.Avaliacao.Etapas.Single().Id, _banca.Id));
        (banca.PodeAgendar, banca.PodeAbrirLinks, banca.Encerrada).Should().Be((podeAgendar, consulta, false));
        banca.Nome.Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "A banca encerrada continua na resposta, sem poder agendar, e os links seguem como estavam")]
    public async Task ConsultarAsync_BancaEncerrada_NaoPodeAgendar()
    {
        Publicar(comForma: true);
        _encerramentos.ListarEncerradasAsync(_processoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { _banca.Id });
        DecisoesDeAcessoDeTeste acesso = new DecisoesDeAcessoDeTeste(
            "servidora", PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaConsultar).DesignadaA(_banca.Id);

        BancaComSessoesDto banca = (await ConsultarAsync(acesso.Verificador)).Value!.Single();

        (banca.PodeAgendar, banca.PodeAbrirLinks, banca.Encerrada).Should().Be((false, true, true));
    }

    [Theory(DisplayName = "A banca aparece com o nome que a unidade deu a ela e, sem nome, com a citação da configuração")]
    [InlineData("Banca da manhã")]
    [InlineData(null)]
    public async Task ConsultarAsync_NomeDaBanca(string? dadoPelaUnidade)
    {
        ConfiguracaoPublicada configuracao = Publicar(comForma: true);
        string citacao = configuracao.Avaliacao.Etapas.Single().Declaracao().Bancas.Declaradas.Single().Citacao;
        _processos.ListarBancasNoCadastroDaUnidadeAsync(_processoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(_banca.Id, null, dadoPelaUnidade)]);
        DecisoesDeAcessoDeTeste acesso = new("servidora", PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);

        (await ConsultarAsync(acesso.Verificador)).Value!.Single().Nome.Should().Be(dadoPelaUnidade ?? citacao);
    }

    [Fact(DisplayName = "Quem só agenda pela unidade, sem estar na banca nem indicá-la, não vê a banca")]
    public async Task ConsultarAsync_SoComAgendar_OmiteABanca()
    {
        Publicar(comForma: true);
        DecisoesDeAcessoDeTeste acesso = new("servidora", PermissaoSelecao.SessoesDaBancaAgendar);

        (await ConsultarAsync(acesso.Verificador)).Value.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem permissão, sem designação ou só com a permissão em outra unidade, a banca não aparece")]
    public async Task ConsultarAsync_SemAcesso_OmiteABanca()
    {
        Publicar(comForma: true);
        DecisoesDeAcessoDeTeste semPermissao = new("servidora");
        DecisoesDeAcessoDeTeste semDesignacao = new("servidora", PermissaoSelecao.SessoesDaBancaConsultar);
        DecisoesDeAcessoDeTeste emOutraUnidade = new DecisoesDeAcessoDeTeste("servidora", PermissaoSelecao.SessoesDaBancaAgendar)
            .NaUnidade(PermissaoSelecao.SessoesDaBancaAgendar, Guid.CreateVersion7());

        foreach (DecisoesDeAcessoDeTeste acesso in (DecisoesDeAcessoDeTeste[])[semPermissao, semDesignacao, emOutraUnidade])
        {
            (await ConsultarAsync(acesso.Verificador)).Value.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task ConsultarAsync_SemChamadaESemFormaNaVigente_NaoPerguntaAoAcesso()
    {
        Publicar(comForma: false);
        DecisoesDeAcessoDeTeste acesso = new("servidora", PermissaoSelecao.SessoesDaBancaAgendar);

        (await ConsultarAsync(acesso.Verificador)).Value.Should().BeEmpty();

        await acesso.Verificador.DidNotReceiveWithAnyArgs().PodeAsync(default!, default, default);
    }

    [Fact]
    public async Task ConsultarAsync_FormaNaVigente_ApareceSemLerAsVersoesDasChamadas()
    {
        Publicar(comForma: true);

        (await ConsultarAsync(QuemAgenda().Verificador)).Value.Should().ContainSingle();

        await _cadastros.DidNotReceiveWithAnyArgs().ListarVersoesDasChamadasAsync(default, default);
    }

    [Theory(DisplayName = "Sem a forma na vigente, a banca aparece só quando a versão que uma chamada segue a declara")]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task ConsultarAsync_FormaAusenteNaVigente_ValeAVersaoDaChamada(bool chamadaDeclara, int bancas)
    {
        Publicar(comForma: false);
        PublicarVersaoDaChamada(chamadaDeclara);

        (await ConsultarAsync(QuemAgenda().Verificador)).Value.Should().HaveCount(bancas);
    }

    [Fact]
    public async Task ConsultarAsync_IdentidadeIncompleta_Recusa()
    {
        Publicar(comForma: true);
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.PodeAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.IdentidadeIncompleta);

        (await ConsultarAsync(verificador)).Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentidadeIncompleta);
    }

    private static IEnumerable<PermissaoSelecao> Permissoes(bool conduz, bool agenda, bool consulta)
    {
        if (conduz) yield return PermissaoSelecao.SessoesDaBancaConduzir;
        if (agenda) yield return PermissaoSelecao.SessoesDaBancaAgendar;
        if (consulta) yield return PermissaoSelecao.SessoesDaBancaConsultar;
    }

    private ConfiguracaoPublicada Publicar(bool comForma)
    {
        if (comForma) _banca.DeclararSessaoELiberacao(Presencial(), null);
        ConfiguracaoPublicada configuracao = BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        return configuracao;
    }

    // A mesma banca, pelo mesmo identificador, como a versão que a chamada segue a publicou.
    private void PublicarVersaoDaChamada(bool comForma)
    {
        BancaDaEtapa daChamada = BancaDaEtapa.ReconstruirDosDadosSalvos(_banca.Chave, _banca.Id, _banca.Tipo, _banca.RegraDeDeliberacao);
        if (comForma) daChamada.DeclararSessaoELiberacao(Presencial(), null);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, BancaQueAvaliaCadastrosDeTeste.Configuracao(daChamada));
        _processos.ObterVersaoDoProcessoAsync(_processoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _cadastros.ListarVersoesDasChamadasAsync(_banca.Id, Arg.Any<CancellationToken>()).Returns([versao.Id]);
    }

    private static SessaoDaBanca Presencial() => SessaoDaBanca.Criar("PRESENCIAL", "Sala 3", null, "banca").Value!;

    private static DecisoesDeAcessoDeTeste QuemAgenda() =>
        new("servidora", PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);

    private Task<Result<IReadOnlyList<BancaComSessoesDto>>> ConsultarAsync(IVerificadorDeAcesso verificador) =>
        new CapacidadesNaAgendaDasBancas(Resolvedor(), verificador, _encerramentos).ConsultarAsync(_processoId, CancellationToken.None);

    private ResolvedorDoAtoDaAgendaDasBancas Resolvedor() =>
        new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), _cadastros, new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo));
}
