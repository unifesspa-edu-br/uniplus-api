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
    private readonly EtapaProcesso _etapaDaNota = EtapaDaNota(Fase);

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
        Resolvedor(agora).ResolverAsync(_processoId, _etapaDaNota.Id, CancellationToken.None);

    [Fact(DisplayName = "resolve o ato da banca na versão vigente do processo, com a fase, a unidade e a versão")]
    public async Task VersaoVigente_ResolveOAto()
    {
        BancaRequerida banca = BancaDeImportacao("homologacao");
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
        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeImportacao("homologacao")])], _etapaDaNota));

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
        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeImportacao("homologacao_a"), BancaDeImportacao("homologacao_b")])], _etapaDaNota));
        (await Resolver()).Should().BeNull();

        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeImportacao("homologacao")], semUnidade: true)], _etapaDaNota));
        (await Resolver()).Should().BeNull();
    }

    [Fact(DisplayName = "a etapa que não é da configuração vigente não tem ato")]
    public async Task EtapaDeFora_SemAto()
    {
        Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeImportacao("homologacao")])], _etapaDaNota));

        (await Resolvedor().ResolverAsync(_processoId, Guid.CreateVersion7(), CancellationToken.None)).Should().BeNull();
    }

    private void Responder(ResultadoDoAcesso resultado, Guid? bancaId = null) => _verificador
        .AvaliarAsync(
            Arg.Any<PermissionRequirement>(),
            Arg.Is<ResourceContext?>(recurso => bancaId == null || recurso!.Banca!.BancaId == bancaId),
            Arg.Any<CancellationToken>())
        .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(
            resultado, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));

    private Task<ResultadoDoAcesso> ExigirEmAlgumaBanca() =>
        Resolvedor().ExigirEmAlgumaBancaAsync(_verificador, _processoId, PermissaoSelecao.EnviosDoInepConsultar, CancellationToken.None);

    private void VigenteComDuasBancas(out BancaRequerida primeira, out BancaRequerida segunda)
    {
        primeira = BancaDeImportacao("homologacao_a");
        segunda = BancaDeImportacao("homologacao_b");
        Vigente(Configuracao(
            [FaseQueConfirmaOInep("HOMOLOGACAO_A", 1, 2026, [primeira]), FaseQueConfirmaOInep("HOMOLOGACAO_B", 2, 2025, [segunda])], EtapaDaNota("HOMOLOGACAO_A"), EtapaDaNota("HOMOLOGACAO_B")));
    }

    private static ResourceContext RecursoDaDecisao(DecisaoDeAcesso decisao) => decisao switch
    {
        DecisaoPermitida permitida => permitida.Resource,
        DecisaoNegada negada => negada.Resource,
        _ => throw new InvalidOperationException("A decisão sem sujeito não tem recurso."),
    };

    private async Task ConferirRegistroDoPedidoAsync(params (Guid Banca, ResultadoDoAcesso Resultado)[] esperadas)
    {
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Count == esperadas.Length
                && decisoes.Zip(esperadas).All(par => par.First.Resultado == par.Second.Resultado
                    && RecursoDaDecisao(par.First).Banca!.BancaId == par.Second.Banca)),
            IntencaoDoRegistro.Pedido,
            Arg.Any<CancellationToken>());
        await _verificador.ReceivedWithAnyArgs(1).RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "a permissão concedida só numa das bancas do processo basta, e o pedido registra a banca que permitiu")]
    public async Task ExigirEmAlgumaBanca_PermitidaSoNaSegundaBanca_PermitidoERegistraASegunda()
    {
        VigenteComDuasBancas(out _, out BancaRequerida segunda);
        Responder(ResultadoDoAcesso.Negado);
        Responder(ResultadoDoAcesso.Permitido, segunda.Id);

        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Permitido);

        await ConferirRegistroDoPedidoAsync((segunda.Id, ResultadoDoAcesso.Permitido));
    }

    [Fact(DisplayName = "a pessoa sem permissão em nenhuma banca é negada, e o pedido registra a recusa de cada banca")]
    public async Task ExigirEmAlgumaBanca_SemPermissao_NegadoERegistraAsDuasBancas()
    {
        VigenteComDuasBancas(out BancaRequerida primeira, out BancaRequerida segunda);
        Responder(ResultadoDoAcesso.Negado);

        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);

        await ConferirRegistroDoPedidoAsync((primeira.Id, ResultadoDoAcesso.Negado), (segunda.Id, ResultadoDoAcesso.Negado));
    }

    [Fact(DisplayName = "o processo sem banca que consulte o INEP, sem versão vigente ou inexistente é negado sem decidir nem registrar")]
    public async Task ExigirEmAlgumaBanca_SemContexto_NegadoSemDecidirNemRegistrar()
    {
        Vigente(Configuracao([], _etapaDaNota));
        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);

        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(true);
        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);

        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(false);
        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Negado);
        await _verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "o impedimento por inscrição de uma banca vale como recusa quando nenhuma permite, e as recusas das duas são registradas")]
    public async Task ExigirEmAlgumaBanca_ImpedidaNaPrimeiraENegadaNaSegunda_ImpedidoERegistraAsDuas()
    {
        VigenteComDuasBancas(out BancaRequerida primeira, out BancaRequerida segunda);
        Responder(ResultadoDoAcesso.Impedido, primeira.Id);
        Responder(ResultadoDoAcesso.Negado, segunda.Id);

        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Impedido);

        await ConferirRegistroDoPedidoAsync((primeira.Id, ResultadoDoAcesso.Impedido), (segunda.Id, ResultadoDoAcesso.Negado));
    }

    [Fact(DisplayName = "a recusa devolvida não muda quando a ordem das recusas se inverte, e as duas são registradas")]
    public async Task ExigirEmAlgumaBanca_NegadaNaPrimeiraEImpedidaNaSegunda_ImpedidoERegistraAsDuas()
    {
        VigenteComDuasBancas(out BancaRequerida primeira, out BancaRequerida segunda);
        Responder(ResultadoDoAcesso.Negado, primeira.Id);
        Responder(ResultadoDoAcesso.Impedido, segunda.Id);

        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Impedido);

        await ConferirRegistroDoPedidoAsync((primeira.Id, ResultadoDoAcesso.Negado), (segunda.Id, ResultadoDoAcesso.Impedido));
    }

    [Fact(DisplayName = "a identidade incompleta chega a quem decide a resposta, sem avaliar as outras bancas")]
    public async Task ExigirEmAlgumaBanca_IdentidadeIncompleta_Propaga()
    {
        VigenteComDuasBancas(out _, out _);
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(SemSujeito.Instancia);

        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.IdentidadeIncompleta);

        await _verificador.Received(1).AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "a permissão numa banca vale mesmo quando outra banca antes dela deu impedimento, e só a permitida é registrada")]
    public async Task ExigirEmAlgumaBanca_PermitidaDepoisDeImpedimento_PermitidoERegistraAPermitida()
    {
        VigenteComDuasBancas(out BancaRequerida primeira, out BancaRequerida segunda);
        Responder(ResultadoDoAcesso.Impedido, primeira.Id);
        Responder(ResultadoDoAcesso.Permitido, segunda.Id);

        (await ExigirEmAlgumaBanca()).Should().Be(ResultadoDoAcesso.Permitido);

        await ConferirRegistroDoPedidoAsync((segunda.Id, ResultadoDoAcesso.Permitido));
    }

    [Fact(DisplayName = "o registro do pedido que não foi gravado interrompe a requisição, como no pedido sobre um só recurso")]
    public async Task ExigirEmAlgumaBanca_RegistroNaoGravado_Propaga()
    {
        VigenteComDuasBancas(out _, out _);
        Responder(ResultadoDoAcesso.Permitido);
        _verificador.RegistrarDesfechoAsync(Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), Arg.Any<IntencaoDoRegistro>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("sem registro"))));

        Func<Task> decidir = () => ExigirEmAlgumaBanca();

        await decidir.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact(DisplayName = "a falha real de leitura da configuração vigente interrompe como erro, e não vira recusa de acesso")]
    public async Task ExigirEmAlgumaBanca_FalhaDeLeitura_Propaga()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido.")));

        Func<Task> decidir = () => ExigirEmAlgumaBanca();

        (await decidir.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("EnvelopeCodec.ConteudoInvalido");
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }
}
