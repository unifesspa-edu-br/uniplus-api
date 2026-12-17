namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// Quem decide o acesso ao ato do INEP antes de ler o conteúdo da requisição resolve a banca na versão vigente do processo, a
/// mesma que o ato confronta depois: processo que não existe, sem versão vigente ou sem uma só banca, não há ato; a falha real
/// de leitura da configuração vigente não é ausência e interrompe como erro.
/// </summary>
public sealed class ResolvedorDoAtoDaBancaDoInepTests
{
    private const string Fase = "HOMOLOGACAO";
    private const string Edicao = "2026";

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly EtapaProcesso _etapaDaNota = EtapaDaNota();

    private ResolvedorDoAtoDaBancaDoInep Resolvedor(DateTimeOffset? agora = null) =>
        new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), new RelogioFixo(agora ?? DivulgacaoDeTeste.DentroDoPeriodo));

    private VersaoConfiguracao Vigente(ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        return versao;
    }

    private Task<AtoAutorizadoDaBanca?> Resolver(DateTimeOffset? agora = null, string edicao = Edicao) =>
        Resolvedor(agora).ResolverAsync(_processoId, _etapaDaNota.Id, edicao, CancellationToken.None);

    [Fact(DisplayName = "resolve o ato da banca na versão vigente do processo, com a fase, a unidade e a versão")]
    public async Task VersaoVigente_ResolveOAto()
    {
        BancaRequerida banca = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);
        VersaoConfiguracao versao = Vigente(Configuracao([fase], _etapaDaNota));

        AtoAutorizadoDaBanca? ato = await Resolver();

        ato.Should().NotBeNull();
        ato!.VersaoConfiguracaoId.Should().Be(versao.Id);
        ato.Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
        ato.Vinculos.BancaId.Should().Be(banca.Id);
        ato.Vinculos.VersaoConfiguracaoId.Should().Be(versao.Id);
        ato.TipoFaseOrigemId.Should().Be(fase.TipoFaseOrigemId);
        ato.Origem.Should().Be(new OrigemDoAtoDaBanca(fase.TipoFaseOrigemId, versao.Id, banca.Id));
        ato.Recurso(_processoId, ClassificacaoDeProtecao.Interno).Value!.Banca!.VersaoConfiguracaoId.Should().Be(versao.Id);
    }

    [Fact(DisplayName = "lê a versão vigente no instante do relógio, e não a de maior número")]
    public async Task LeAVersaoVigenteNoInstante()
    {
        DateTimeOffset agora = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota));

        await Resolver(agora);

        await _processos.Received(1).ObterVersaoVigenteAsync(_processoId, agora, Arg.Any<CancellationToken>());
        await _processos.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
    }

    [Fact(DisplayName = "o processo que não existe não tem ato")]
    public async Task ProcessoInexistente_SemAto()
    {
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(false);

        (await Resolver()).Should().BeNull();
    }

    [Fact(DisplayName = "o processo sem versão vigente no instante não tem ato")]
    public async Task SemVersaoVigente_SemAto()
    {
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(true);

        (await Resolver()).Should().BeNull();
    }

    [Fact(DisplayName = "a falha ao reconstituir a configuração vigente interrompe como erro, e não vira processo inexistente")]
    public async Task FalhaDeReidratacao_Propaga()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido.")));

        Func<Task> resolver = () => Resolver();

        (await resolver.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("EnvelopeCodec.ConteudoInvalido");
    }

    [Fact(DisplayName = "a versão do arquivo congelado que o sistema não reconhece interrompe como erro")]
    public async Task VersaoDoArquivoDesconhecida_Propaga()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(false);

        Func<Task> resolver = () => Resolver();

        await resolver.Should().ThrowAsync<InvalidOperationException>();
        _codecs.DidNotReceiveWithAnyArgs().Reidratar(default!);
    }

    [Fact(DisplayName = "a edição que nenhuma fase confirma, a mais de uma banca e a fase sem unidade não têm ato")]
    public async Task SemUmaSoBanca_SemAto()
    {
        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a"), BancaDeHomologacao("homologacao_b")])], _etapaDaNota));
        (await Resolver()).Should().BeNull();

        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota));
        (await Resolver(edicao: "2025")).Should().BeNull();

        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")], semUnidade: true)], _etapaDaNota));
        (await Resolver()).Should().BeNull();
    }

    [Fact(DisplayName = "a etapa que não é da configuração vigente não tem ato")]
    public async Task EtapaDeFora_SemAto()
    {
        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota));

        (await Resolvedor().ResolverAsync(_processoId, Guid.CreateVersion7(), Edicao, CancellationToken.None)).Should().BeNull();
    }

    private void Responder(ResultadoDoAcesso resultado, Guid? bancaId = null) => _verificador
        .PodeAsync(
            Arg.Any<PermissionRequirement>(),
            Arg.Is<ResourceContext?>(recurso => bancaId == null || recurso!.Banca!.BancaId == bancaId),
            Arg.Any<CancellationToken>())
        .Returns(resultado);

    private Task<ResultadoDoAcesso> PodeEmAlgumaBanca() =>
        Resolvedor().PodeEmAlgumaBancaAsync(_verificador, _processoId, PermissaoSelecao.EnviosDoInepConsultar, CancellationToken.None);

    private void VigenteComDuasBancas(out BancaRequerida primeira, out BancaRequerida segunda)
    {
        primeira = BancaDeHomologacao("homologacao_a");
        segunda = BancaDeHomologacao("homologacao_b");
        Vigente(Configuracao(
            [FaseQueConfirmaOInep("HOMOLOGACAO_A", 1, 2026, [primeira]), FaseQueConfirmaOInep("HOMOLOGACAO_B", 2, 2025, [segunda])], _etapaDaNota));
    }

    [Fact(DisplayName = "a permissão concedida só numa das bancas do processo basta, sem apontar edição")]
    public async Task PodeEmAlgumaBanca_PermitidaSoNaSegundaBanca_Permitido()
    {
        VigenteComDuasBancas(out _, out BancaRequerida segunda);
        Responder(ResultadoDoAcesso.Negado);
        Responder(ResultadoDoAcesso.Permitido, segunda.Id);

        (await PodeEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Permitido);
    }

    [Fact(DisplayName = "a pessoa sem permissão em nenhuma banca é negada")]
    public async Task PodeEmAlgumaBanca_SemPermissao_Negado()
    {
        VigenteComDuasBancas(out _, out _);
        Responder(ResultadoDoAcesso.Negado);

        (await PodeEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);
    }

    [Fact(DisplayName = "o processo sem banca que consulte o INEP, sem versão vigente ou inexistente é negado sem perguntar a permissão")]
    public async Task PodeEmAlgumaBanca_SemContexto_NegadoSemPerguntar()
    {
        Vigente(Configuracao([], _etapaDaNota));
        (await PodeEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);

        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(true);
        (await PodeEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);

        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(false);
        (await PodeEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);
        await _verificador.DidNotReceiveWithAnyArgs().PodeAsync(default!, default, default);
    }

    [Theory(DisplayName = "a identidade incompleta e o impedimento por inscrição chegam a quem decide a resposta")]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task PodeEmAlgumaBanca_RecusaEspecifica_Propaga(ResultadoDoAcesso recusa)
    {
        VigenteComDuasBancas(out _, out _);
        Responder(recusa);

        (await PodeEmAlgumaBanca()).Should().Be(recusa);
    }

    [Fact(DisplayName = "a permissão numa banca vale mesmo quando outra banca antes dela deu impedimento")]
    public async Task PodeEmAlgumaBanca_PermitidaDepoisDeImpedimento_Permitido()
    {
        VigenteComDuasBancas(out BancaRequerida primeira, out BancaRequerida segunda);
        Responder(ResultadoDoAcesso.Impedido, primeira.Id);
        Responder(ResultadoDoAcesso.Permitido, segunda.Id);

        (await PodeEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Permitido);
    }

    [Fact(DisplayName = "a falha real de leitura da configuração vigente interrompe como erro, e não vira recusa de acesso")]
    public async Task PodeEmAlgumaBanca_FalhaDeLeitura_Propaga()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido.")));

        Func<Task> decidir = () => PodeEmAlgumaBanca();

        (await decidir.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("EnvelopeCodec.ConteudoInvalido");
    }
}
