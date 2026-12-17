namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// O lugar da banca (fase e etapa) vale na versão publicada que os vínculos apontam, lida pelo identificador e só se for do
/// processo: a banca de outro lugar, a que a versão não declara e a versão de outro processo não estão no lugar.
/// </summary>
public sealed class LugarDaBancaNaVersaoTests
{
    private const string CodigoDaFase = "HOMOLOGACAO";

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly BancaRequerida _bancaDaFase = BancaDeHomologacao("homologacao_fase");
    private readonly BancaDaEtapa _bancaDaEtapa = BancaDeHomologacaoNaEtapa("homologacao_etapa");
    private readonly FaseCronograma _fase;
    private readonly EtapaProcesso _etapa;
    private readonly VersaoConfiguracao _versao;

    public LugarDaBancaNaVersaoTests()
    {
        _fase = FaseQueConfirmaOInep(CodigoDaFase, 1, 2026, [_bancaDaFase]);
        _etapa = EtapaDaNota(CodigoDaFase, _bancaDaEtapa);
        _versao = PublicarVersao(Configuracao([_fase], _etapa));
    }

    private LugarDaBancaNaVersao Lugares() => new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs));

    private VersaoConfiguracao PublicarVersao(ConfiguracaoPublicada configuracao, Guid? processoId = null)
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId ?? _processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
        _processos.ObterVersaoDoProcessoAsync(versao.ProcessoSeletivoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        return versao;
    }

    private static VinculosDaBanca Vinculos(Guid faseId, Guid bancaId, Guid? etapaId = null) =>
        VinculosDaBanca.From(faseId, bancaId, etapaId).Value!;

    private Task<bool> EstaNoLugar(VinculosDaBanca banca, Guid? versaoId = null, Guid? processoId = null) =>
        Lugares().EstaNoLugarAsync(processoId ?? _processoId, versaoId ?? _versao.Id, banca, CancellationToken.None);

    [Fact(DisplayName = "a banca da fase está no lugar na fase em que a versão a declara, sem etapa")]
    public async Task BancaDaFase_NaFaseDaVersao_EstaNoLugar() =>
        (await EstaNoLugar(Vinculos(_fase.Id, _bancaDaFase.Id))).Should().BeTrue();

    [Fact(DisplayName = "a banca da etapa está no lugar na fase e na etapa em que a versão a declara")]
    public async Task BancaDaEtapa_NaEtapaDaVersao_EstaNoLugar() =>
        (await EstaNoLugar(Vinculos(_fase.Id, _bancaDaEtapa.Id, _etapa.Id))).Should().BeTrue();

    [Fact(DisplayName = "a banca da fase não está no lugar em outra fase")]
    public async Task BancaDaFase_EmOutraFase_NaoEstaNoLugar() =>
        (await EstaNoLugar(Vinculos(Guid.CreateVersion7(), _bancaDaFase.Id))).Should().BeFalse();

    [Fact(DisplayName = "a banca da etapa não está no lugar em outra fase")]
    public async Task BancaDaEtapa_EmOutraFase_NaoEstaNoLugar() =>
        (await EstaNoLugar(Vinculos(Guid.CreateVersion7(), _bancaDaEtapa.Id, _etapa.Id))).Should().BeFalse();

    [Fact(DisplayName = "a banca da etapa não está no lugar em outra etapa, nem sem etapa")]
    public async Task BancaDaEtapa_EmOutraEtapaOuSemEtapa_NaoEstaNoLugar()
    {
        (await EstaNoLugar(Vinculos(_fase.Id, _bancaDaEtapa.Id, Guid.CreateVersion7()))).Should().BeFalse();
        (await EstaNoLugar(Vinculos(_fase.Id, _bancaDaEtapa.Id))).Should().BeFalse();
    }

    [Fact(DisplayName = "a banca da fase não está no lugar quando os vínculos apontam uma etapa")]
    public async Task BancaDaFase_ComEtapa_NaoEstaNoLugar() =>
        (await EstaNoLugar(Vinculos(_fase.Id, _bancaDaFase.Id, _etapa.Id))).Should().BeFalse();

    [Fact(DisplayName = "a banca que a versão não declara não está no lugar")]
    public async Task BancaAusenteDaVersao_NaoEstaNoLugar() =>
        (await EstaNoLugar(Vinculos(_fase.Id, Guid.CreateVersion7()))).Should().BeFalse();

    [Fact(DisplayName = "a versão que retirou a banca a nega, e a versão anterior ainda a confirma")]
    public async Task BancaRetiradaNaOutraVersao_ValeNaVersaoDeCadaUma()
    {
        FaseCronograma faseSemBanca = FaseQueConfirmaOInep(CodigoDaFase, 1, 2026, [BancaDeHomologacao("homologacao_outra")]);
        VersaoConfiguracao retificada = PublicarVersao(Configuracao([faseSemBanca], EtapaDaNota()));
        VinculosDaBanca banca = Vinculos(_fase.Id, _bancaDaFase.Id);

        (await EstaNoLugar(banca, _versao.Id)).Should().BeTrue();
        (await EstaNoLugar(banca, retificada.Id)).Should().BeFalse();
    }

    [Fact(DisplayName = "a versão de outro processo não tem banca no lugar")]
    public async Task VersaoDeOutroProcesso_NaoEstaNoLugar()
    {
        Guid outroProcesso = Guid.CreateVersion7();
        _processos.ObterVersaoDoProcessoAsync(outroProcesso, _versao.Id, Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);

        (await EstaNoLugar(Vinculos(_fase.Id, _bancaDaFase.Id), processoId: outroProcesso)).Should().BeFalse();
        _codecs.DidNotReceiveWithAnyArgs().Reidratar(default!);
    }

    [Fact(DisplayName = "a versão que não existe não tem banca no lugar")]
    public async Task VersaoInexistente_NaoEstaNoLugar() =>
        (await EstaNoLugar(Vinculos(_fase.Id, _bancaDaFase.Id), versaoId: Guid.CreateVersion7())).Should().BeFalse();

    [Fact(DisplayName = "a mesma versão é lida uma só vez, mesmo com várias conferências")]
    public async Task MesmaVersao_ELidaUmaSoVez()
    {
        LugarDaBancaNaVersao lugares = Lugares();

        await lugares.EstaNoLugarAsync(_processoId, _versao.Id, Vinculos(_fase.Id, _bancaDaFase.Id), CancellationToken.None);
        await lugares.EstaNoLugarAsync(_processoId, _versao.Id, Vinculos(_fase.Id, _bancaDaEtapa.Id, _etapa.Id), CancellationToken.None);

        await _processos.Received(1).ObterVersaoDoProcessoAsync(_processoId, _versao.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "a configuração da versão que existe e não se reconstitui interrompe como erro, e não vira banca fora do lugar")]
    public async Task VersaoQueNaoSeReconstitui_Propaga()
    {
        VersaoConfiguracao ilegivel = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _processos.ObterVersaoDoProcessoAsync(_processoId, ilegivel.Id, Arg.Any<CancellationToken>()).Returns(ilegivel);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(ilegivel).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido.")));

        Func<Task> conferir = () => EstaNoLugar(Vinculos(_fase.Id, _bancaDaFase.Id), versaoId: ilegivel.Id);

        (await conferir.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("EnvelopeCodec.ConteudoInvalido");
    }
}
