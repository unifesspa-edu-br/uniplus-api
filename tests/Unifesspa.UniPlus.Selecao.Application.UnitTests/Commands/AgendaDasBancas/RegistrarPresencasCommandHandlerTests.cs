namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDasPresencas;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

public sealed class RegistrarPresencasCommandHandlerTests
{
    private const string Justificativa = "justificativaDaCorrecao";
    private static readonly (string? Campo, string Codigo)[] RecusasDeTudo =
    [
        (null, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado),
        (null, SessaoDaBancaErrorCodes.AindaNaoComecou),
        ("registros[2].participacaoId", CodigosDeValidacao.Obrigatorio),
        ("registros[2].situacao", CodigosDeValidacao.Formato),
        ("registros[3].participacaoId", CodigosDeValidacao.Obrigatorio),
        ("registros[3].situacao", CodigosDeValidacao.Obrigatorio),
        (Justificativa, CodigosDeValidacao.Tamanho),
        ("registros[1].participacaoId", CodigosDeValidacao.Regra),
        ("registros[4].participacaoId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
        ("registros[5].participacaoId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
        ("registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto),
        ("registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaConcluida),
        ("registros[4].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
        ("registros[5].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
        ("registros[0]", SessaoDaBancaErrorCodes.PresencaSemAlteracao),
    ];

    private readonly CenarioDasPresencas _cenario = new();
    private readonly SessaoAgendada _sessao;
    private readonly Guid _participacaoId;

    public RegistrarPresencasCommandHandlerTests()
    {
        (_sessao, ParticipantePedido pessoa) = _cenario.Agenda.NovaSessao();
        _participacaoId = pessoa.ParticipacaoAnteriorId!.Value;
    }

    private CenarioDaAgendaDeTeste Agenda => _cenario.Agenda;

    private List<PresencaNaSessao> Registros => Agenda.Presencas.Registros;

    [Fact]
    public async Task Handle_Falta_GravaComQuemRegistrouEOInstanteDepoisDosBloqueios()
    {
        Result<SessaoDaBancaGravadaDto> resultado = await _cenario.RegistrarAsync(_sessao, _cenario.Falta(_participacaoId));

        resultado.Value.Should().Be(new SessaoDaBancaGravadaDto(_sessao.Id, 2));
        PresencaNaSessao gravada = Registros.Should().ContainSingle().Subject;
        (gravada.ParticipacaoId, gravada.Situacao, gravada.MotivoId, gravada.Numero, gravada.Justificativa)
            .Should().Be((_participacaoId, SituacaoDaPresenca.Falta, _cenario.MotivoDaFalta, 1, null));
        (gravada.RegistradaPorEmissor, gravada.RegistradaPorContaId, gravada.RegistradaEm).Should().Be((Presidencia.Emissor, Presidencia.ContaId, Inicio));
        await Agenda.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A tolerância é a que valia quando a sessão foi marcada, e a mudança posterior não a altera")]
    public async Task Handle_FaltaDentroDaTolerancia_RecusaAteOFimDela()
    {
        _cenario.InformarTolerancia(15, _sessao.AgendadaEm.AddDays(-1));
        _cenario.InformarTolerancia(0, _sessao.AgendadaEm.AddDays(1));
        Agenda.PassarOTempoAte(Inicio.AddMinutes(14));

        await ConferirSemGravarAsync(Agenda, await _cenario.RegistrarAsync(_sessao, _cenario.Falta(_participacaoId)),
            ("registros[0].situacao", SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia));
        Agenda.PassarOTempoAte(Inicio.AddMinutes(15));
        (await _cenario.RegistrarAsync(_sessao, _cenario.Falta(_participacaoId))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Depois de prorrogado o envio, o registro novo é recusado e a correção é aceita")]
    public async Task Handle_EnvioProrrogado_RecusaORegistroNovoEAceitaACorrecao()
    {
        (SessaoAgendada outra, ParticipantePedido semRegistro) = Agenda.NovaSessao();
        await RegistrarFaltaAnteriorAsync();
        Agenda.TerminarOEnvioEm(Inicio);

        await ConferirSemGravarAsync(Agenda, await _cenario.RegistrarAsync(outra, Presente(semRegistro.ParticipacaoAnteriorId)),
            ("registros[0]", SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
        (await _cenario.CorrigirAsync(_sessao, Presente(_participacaoId))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Lançar e corrigir não mudam o número do aviso nem guardam evento a publicar")]
    public async Task Handle_LancarECorrigir_NaoAvisaNinguem()
    {
        await _cenario.RegistrarAsync(_sessao, _cenario.Falta(_participacaoId));
        (await _cenario.CorrigirAsync(_sessao, Presente(_participacaoId))).IsSuccess.Should().BeTrue();

        (_sessao.VersaoDaSessao, _sessao.NumeroDoAviso).Should().Be((3, 1));
        _sessao.DomainEvents.Should().BeEmpty();
        Registros.Select(registro => (registro.Numero, registro.Situacao, registro.Justificativa)).Should().Equal(
            (1, SituacaoDaPresenca.Falta, null), (2, SituacaoDaPresenca.Presente, Cifrada));
    }

    [Fact(DisplayName = "A cifra vem antes de qualquer bloqueio, e os bloqueios são o processo, a banca, a sessão e as avaliações dela")]
    public async Task Handle_Correcao_CifraEBloqueiaNaOrdem()
    {
        await RegistrarFaltaAnteriorAsync();

        await _cenario.CorrigirAsync(_sessao, Presente(_participacaoId));

        Received.InOrder(() =>
        {
            _ = _cenario.Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>());
            TomarOsBloqueios();
            _ = Agenda.Relogio.GetUtcNow();
            _ = Agenda.Agenda.ObterNaBancaAsync(_sessao.Id, Agenda.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = _cenario.Atos.ListarDoProcessoAsync(Agenda.Banca.ProcessoSeletivoId, Arg.Any<CancellationToken>());
            _ = Agenda.Agenda.ListarPresencasAsync(_sessao.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Acesso, versão, encerramento, existência e versão lida: a primeira recusa interrompe as outras")]
    public async Task Handle_RecusasQueInterrompem_SaemUmaDeCadaVezNaOrdem()
    {
        _cenario.PublicarResultado();
        await ConferirAsync(SessaoDaBancaErrorCodes.PrecondicaoFalhou);

        Agenda.Agenda.ObterNaBancaAsync(_sessao.Id, Agenda.Banca.BancaId, Arg.Any<CancellationToken>()).Returns((SessaoAgendada?)null);
        await ConferirAsync(SessaoDaBancaErrorCodes.NaoEncontrada);
        Agenda.EncerrarABanca();
        await ConferirAsync(CadastroDaBancaErrorCodes.BancaEncerrada);
        Agenda.EntrarEmVigorOutraVersao();
        await ConferirAsync(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        Agenda.Perder(Registrar);
        await ConferirAsync(AtoDaBancaErrorCodes.DesignacaoMudou);
    }

    [Fact(DisplayName = "As recusas independentes saem todas no mesmo pedido, na ordem do contrato")]
    public async Task Handle_TudoErrado_DevolveASequenciaInteira()
    {
        await RegistrarFaltaAnteriorAsync();
        _cenario.PublicarResultado();
        Agenda.PassarOTempoAte(Inicio.AddMinutes(-1));
        Agenda.Presencas.ComVoto.Add(_participacaoId);
        Agenda.Presencas.ComParecer.Add(_participacaoId);

        Result<SessaoDaBancaGravadaDto> resultado = await _cenario.PedirAsync(_sessao, new string('a', 501), null, TudoErrado());

        await ConferirSemGravarAsync(Agenda, resultado, RecusasDeTudo);
        await _cenario.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_FaltaDeQuemTemVoto_NaoGravaEAPresencaEAceita()
    {
        Agenda.Presencas.ComVoto.Add(_participacaoId);

        await ConferirSemGravarAsync(Agenda, await _cenario.RegistrarAsync(_sessao, _cenario.Falta(_participacaoId)),
            ("registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
        (await _cenario.RegistrarAsync(_sessao, Presente(_participacaoId))).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, CodigosDeValidacao.Obrigatorio)]
    [InlineData(101, CodigosDeValidacao.Tamanho)]
    public async Task Handle_QuantidadeForaDoLimite_RecusaSoAQuantidade(int quantidade, string codigo) =>
        await ConferirSemGravarAsync(Agenda, await _cenario.RegistrarAsync(_sessao, [.. Enumerable.Repeat(Presente(null), quantidade)]), ("registros", codigo));

    [Fact]
    public async Task Handle_SemALista_Recusa() =>
        await ConferirSemGravarAsync(Agenda, await _cenario.PedirAsync(_sessao, null, null, registros: null), ("registros", CodigosDeValidacao.Obrigatorio));

    [Theory(DisplayName = "O tamanho da justificativa conta os espaços das pontas; em branco, ela não foi informada")]
    [InlineData(490, 10, null)]
    [InlineData(490, 11, CodigosDeValidacao.Tamanho)]
    [InlineData(0, 5, AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida)]
    public async Task Handle_Justificativa_ConfereComoFoiDigitada(int letras, int espacos, string? codigo)
    {
        await _cenario.RegistrarAsync(_sessao, _cenario.Falta(_participacaoId));

        Result<SessaoDaBancaGravadaDto> resultado = await _cenario.PedirAsync(
            _sessao, new string('a', letras) + new string(' ', espacos), null, Presente(_participacaoId));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(codigo is null ? [] : [(Justificativa, codigo)]);
    }

    [Fact]
    public async Task Handle_JustificativaComCaractereInvisivel_Recusa() =>
        await ConferirSemGravarAsync(Agenda, await _cenario.PedirAsync(_sessao, "texto\0", null, _cenario.Falta(_participacaoId)),
            (Justificativa, CodigosDeValidacao.Formato), (Justificativa, AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida));

    [Fact(DisplayName = "Quando não se consegue ler se o resultado saiu, nada é gravado, e a falha sai sozinha")]
    public async Task Handle_PublicacaoIlegivel_Falha()
    {
        Agenda.Codecs.Reidratar(Agenda.VersaoVigente).Returns(Result<Abstractions.EnvelopeReidratado>.Failure(new DomainError("Teste.Ilegivel", "Versão ilegível.")));

        Result<SessaoDaBancaGravadaDto> resultado = await _cenario.RegistrarAsync(_sessao, Presente(null));

        resultado.Errors.Should().ContainSingle();
        await Agenda.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory(DisplayName = "Quem perde a disputa pela sessão ou pelo número do registro recebe a recusa da versão")]
    [InlineData(null)]
    [InlineData("ux_presencas_na_sessao_numero")]
    public async Task Handle_OutraPessoaGravaAntes_DescartaERecusaAPrecondicao(string? indice)
    {
        Agenda.FalharAoGravar(indice is null
            ? new DbUpdateConcurrencyException() : new DbUpdateException("repetição de teste", new RepeticaoNoIndiceUnicoDeTeste(indice)));

        Result<SessaoDaBancaGravadaDto> resultado = await _cenario.RegistrarAsync(_sessao, Presente(_participacaoId));

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.PrecondicaoFalhou);
        Agenda.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public void ToString_Pedido_NaoTrazASituacaoNemAJustificativa()
    {
        RegistrarPresencasCommand pedido = new(Agenda.Alvo(_sessao), [_cenario.Falta(_participacaoId)], "Texto da justificativa");

        $"{pedido}{pedido.Registros![0]}".Should().NotContain("FALTA").And.NotContain("Texto da justificativa");
    }

    // As três chamadas esperadas, na ordem.
    private void TomarOsBloqueios()
    {
        _ = Agenda.Processos.TravarParaLeituraAsync(Agenda.Banca.ProcessoSeletivoId, Arg.Any<CancellationToken>());
        _ = Agenda.Composicoes.TravarParaDecidirAsync(Agenda.Banca.ProcessoSeletivoId, Agenda.Banca.BancaId, Arg.Any<CancellationToken>());
        _ = Agenda.Agenda.TravarSessoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == _sessao.Id), Agenda.Banca.BancaId, Arg.Any<CancellationToken>());
        _ = Agenda.Agenda.ListarAvaliacoesDaSessaoAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == _sessao.Id), Arg.Any<CancellationToken>());
        _ = Agenda.Avaliacoes.TravarAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1), Agenda.Banca.BancaId, Arg.Any<CancellationToken>());
    }

    // A falta de que o teste parte, sem as chamadas que ela fez aos colaboradores.
    private async Task RegistrarFaltaAnteriorAsync()
    {
        (await _cenario.RegistrarAsync(_sessao, _cenario.Falta(_participacaoId))).IsSuccess.Should().BeTrue();
        foreach (object colaborador in new object[] { Agenda.Processos, Agenda.Composicoes, Agenda.Agenda, Agenda.Avaliacoes, Agenda.Relogio, Agenda.Unidade, _cenario.Atos })
        {
            colaborador.ClearReceivedCalls();
        }
    }

    private PresencaInformada[] TudoErrado() =>
    [
        _cenario.Falta(_participacaoId), Presente(_participacaoId), new(null, "AUSENTE", null), new(null, null, null),
        _cenario.Falta(Guid.CreateVersion7()) with { MotivoId = _cenario.MotivoFavoravel },
        Presente(Guid.CreateVersion7()) with { MotivoId = _cenario.MotivoDaFalta },
    ];

    // O pedido traz também uma versão antiga da sessão e nenhum registro.
    private async Task ConferirAsync(string codigo) => await ConferirSemGravarAsync(
        Agenda, await _cenario.PedirAsync(_sessao, null, PrecondicaoIfMatch.DeTags(["\"9\""]), registros: null), (null, codigo));
}
