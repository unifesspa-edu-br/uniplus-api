namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class RemarcacaoDeQuemFaltouTests
{
    private const string CampoDaPessoa = "participantes[0].participacaoAnteriorId";
    private static readonly DateTimeOffset DepoisDoTermino = Termino.AddMinutes(1);
    private static readonly RemarcacaoDaSessao ComFalta = new(SituacaoParaRemarcar.Impedida, MotivoInformado: false);
    private readonly SessaoAgendada _origem;
    private readonly AvaliacaoNaAgenda _comFalta;

    public RemarcacaoDeQuemFaltouTests()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        (_origem, IReadOnlyList<ParticipanteDaSessao> participantes) = new SessaoAgendadaBuilder().Presencial().Com(avaliacao).Agendar();
        _comFalta = avaliacao with { ParticipacaoVigente = new(participantes[0].Id, _origem) { ParaRemarcar = SituacaoParaRemarcar.Impedida } };
    }

    [Fact]
    public void Incluir_QuemTemFalta_Recusa() =>
        Incluir(Destino(), _comFalta, DepoisDoTermino).Should().Equal((CampoDaPessoa, SessaoDaBancaErrorCodes.RemarcacaoImpedida));

    [Fact]
    public void Incluir_DuranteAOrigem_AFaltaSaiNoLugarDoAndamento() =>
        Incluir(Destino(), _comFalta, Inicio).Should().Equal((CampoDaPessoa, SessaoDaBancaErrorCodes.RemarcacaoImpedida));

    [Fact]
    public void Incluir_NaPropriaSessao_DizQueJaEstaNela() =>
        Incluir(_origem, _comFalta, Agora).Should().Equal((CampoDaPessoa, SessaoDaBancaErrorCodes.ParticipanteIndisponivel));

    [Fact]
    public void Incluir_SemCitarAParticipacao_RecusaSoPorTerMudado() =>
        Destino().ConferirInclusao(SemMotivo([new(_comFalta.ConvocacaoId, null)]), [_comFalta], RegrasCompletas, [], [], DepoisDoTermino).Errors
            .Select(Resumo).Should().Equal((CampoDaPessoa, SessaoDaBancaErrorCodes.ParticipacaoMudou));

    [Fact]
    public void Incluir_DepoisDaCorrecao_Aceita() =>
        Incluir(Destino(), _comFalta with { ParticipacaoVigente = _comFalta.ParticipacaoVigente! with { ParaRemarcar = SituacaoParaRemarcar.Livre } }, DepoisDoTermino)
            .Should().BeEmpty();

    [Fact]
    public void Agendar_VariasRecusas_DevolveADaFaltaNaOrdem()
    {
        AvaliacaoNaAgenda semSessao = Avaliacao();
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial(null).Das(Inicio.AddDays(1), Inicio.AddDays(1)).Pedida();
        SessaoAgendada.ConferirAgendamento(Banca, pedida, SemMotivo([Pedido(_comFalta), new(semSessao.ConvocacaoId, Guid.NewGuid())]), [_comFalta, semSessao],
            new SessaoAgendadaBuilder().Presencial().Regras(), [], DepoisDoTermino).Errors.Select(Resumo).Should().Equal(
                ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
                ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
                ("participantes[1].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
                (CampoDaPessoa, SessaoDaBancaErrorCodes.RemarcacaoImpedida));
    }

    [Fact]
    public void Alterar_ComVariasRecusas_SomaADaFaltaComAsDemais()
    {
        DateTimeOffset passado = Agora.AddDays(-1);
        Alterar(new SessaoAgendadaBuilder().Presencial("Sala\0 2").Das(passado, passado), DepoisDoTermino).Should().Equal(
            ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
            ("local", SessaoDaBancaErrorCodes.AcessoInvalido), (null, SessaoDaBancaErrorCodes.RemarcacaoImpedida));
    }

    [Fact]
    public void Alterar_AntesDoPrimeiroDia_SomaARecusaDaFalta()
    {
        PresencasDeTeste presencas = new();
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Sala 9").Das(Inicio.AddDays(1), Termino.AddDays(1)).Pedida();
        presencas.Sessao.ConferirAlteracao(pedida, RegrasCompletas with { PrimeiroDia = PrimeiroDiaDepoisDe(Inicio.AddDays(1)) }, ComFalta, [], DepoisDoTermino).Errors
            .Select(Resumo).Should().Equal(("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido), (null, SessaoDaBancaErrorCodes.RemarcacaoImpedida));
    }

    [Fact]
    public void Alterar_PeriodoIncompleto_NaoDecideSeHaRemarcacao() =>
        Alterar(new SessaoAgendadaBuilder().Presencial("Sala\0 2").Das(null, Termino), DepoisDoTermino)
            .Should().Equal(("local", SessaoDaBancaErrorCodes.AcessoInvalido));

    [Fact]
    public void Alterar_SemMudancaOuDuranteASessao_InterrompeAntesDaFalta()
    {
        Alterar(new SessaoAgendadaBuilder().Presencial(), DepoisDoTermino).Should().Equal((null, SessaoDaBancaErrorCodes.SemAlteracao));
        Alterar(new SessaoAgendadaBuilder().Presencial("Sala 9"), Inicio).Should().Equal((null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact(DisplayName = "O que a consulta diz que se pode fazer é o que o pedido responde")]
    public void Acoes_ComFalta_TrazAMensagemDaRecusa()
    {
        AcoesDaSessao acoes = _origem.Acoes([], PrimeiroDia, SituacaoParaRemarcar.Impedida, DepoisDoTermino);
        acoes.AlterarDados.Permitida.Should().BeTrue();
        acoes.AlterarHorario.Motivo.Should().Be(SessaoDaBancaErrors.RemarcacaoDaSessaoImpedida().Message);
        acoes.PassarParticipantes.Permitida.Should().BeTrue();
        _origem.RemarcarPessoa(SituacaoParaRemarcar.Impedida, Inicio).Motivo.Should().Be(SessaoDaBancaErrors.RemarcacaoDaPessoaImpedida().Message);
        _origem.RemarcarPessoa(SituacaoParaRemarcar.Livre, Inicio).Motivo.Should().Be(SessaoDaBancaErrors.SessaoDeOrigemEmAndamento().Message);
        _origem.RemarcarPessoa(SituacaoParaRemarcar.Livre, DepoisDoTermino).Permitida.Should().BeTrue();
    }

    [Fact]
    public void Mensagens_DaRemarcacaoImpedida_NaoCitamAFalta()
    {
        string[] mensagens = [SessaoDaBancaErrors.RemarcacaoDaPessoaImpedida().Message, SessaoDaBancaErrors.RemarcacaoDaSessaoImpedida().Message];
        mensagens.Should().OnlyContain(static mensagem => !mensagem.Contains("falta", StringComparison.OrdinalIgnoreCase));
    }

    private static SessaoAgendada Destino() => new SessaoAgendadaBuilder().Presencial().Das(Inicio.AddDays(1), Termino.AddDays(1)).Build();

    private static IEnumerable<(string? Campo, string Codigo)> Incluir(SessaoAgendada destino, AvaliacaoNaAgenda avaliacao, DateTimeOffset agora) =>
        destino.ConferirInclusao(SemMotivo([Pedido(avaliacao)]), [avaliacao], RegrasCompletas, [], [], agora).Errors.Select(Resumo);

    private IEnumerable<(string? Campo, string Codigo)> Alterar(SessaoAgendadaBuilder pedido, DateTimeOffset agora) =>
        _origem.ConferirAlteracao(pedido.Pedida(), RegrasCompletas, ComFalta, [], agora).Errors.Select(Resumo);

    private static (string? Campo, string Codigo) Resumo(FieldError recusa) => (recusa.Field, recusa.Error.Code);
}
