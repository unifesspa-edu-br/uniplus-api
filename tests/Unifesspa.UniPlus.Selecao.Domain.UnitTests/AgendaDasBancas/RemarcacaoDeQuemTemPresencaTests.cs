namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class RemarcacaoDeQuemTemPresencaTests
{
    private const string Motivo = SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido;
    private const string Impedida = SessaoDaBancaErrorCodes.RemarcacaoImpedida;
    private const string CampoDoMotivo = "motivoDaRemarcacao";
    private static readonly DateTimeOffset DepoisDoTermino = Termino.AddMinutes(1);
    private static readonly TextoSensivelCifrado Cifrado = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private readonly SessaoAgendada _origem;
    private readonly AvaliacaoNaAgenda[] _marcadas;

    public RemarcacaoDeQuemTemPresencaTests()
    {
        AvaliacaoNaAgenda[] avaliacoes = [Avaliacao(), Avaliacao()];
        (_origem, IReadOnlyList<ParticipanteDaSessao> participantes) =
            new SessaoAgendadaBuilder().Presencial().Com(avaliacoes).Agendar();
        _marcadas = [.. avaliacoes.Select((avaliacao, posicao) =>
            avaliacao with { ParticipacaoVigente = new(participantes[posicao].Id, _origem) })];
    }

    [Theory(DisplayName = "Só a presença sem voto nem parecer deixa remarcar com o motivo")]
    [InlineData(SituacaoDaPresenca.Presente, false, false, SituacaoParaRemarcar.ExigeMotivo)]
    [InlineData(SituacaoDaPresenca.Presente, true, false, SituacaoParaRemarcar.Impedida)]
    [InlineData(SituacaoDaPresenca.Presente, false, true, SituacaoParaRemarcar.Impedida)]
    [InlineData(SituacaoDaPresenca.Presente, true, true, SituacaoParaRemarcar.Impedida)]
    [InlineData(SituacaoDaPresenca.Falta, false, false, SituacaoParaRemarcar.Impedida)]
    public void ParaRemarcar_DeCadaRegistro(SituacaoDaPresenca presenca, bool voto, bool parecer, SituacaoParaRemarcar esperada) =>
        new RegistroDaBancaNaParticipacao(Guid.NewGuid(), presenca, voto, parecer).ParaRemarcar.Should().Be(esperada);

    [Fact(DisplayName = "Na sessão inteira vale a pessoa em situação mais restritiva")]
    public void MaisRestritiva_DaSessao()
    {
        RegistroDaBancaNaParticipacao presente = new(Guid.NewGuid(), SituacaoDaPresenca.Presente, false, false);
        RegistroDaBancaNaParticipacao faltou = new(Guid.NewGuid(), SituacaoDaPresenca.Falta, false, false);
        RegistroDaBancaNaParticipacao.MaisRestritiva([]).Should().Be(SituacaoParaRemarcar.Livre);
        RegistroDaBancaNaParticipacao.MaisRestritiva([presente]).Should().Be(SituacaoParaRemarcar.ExigeMotivo);
        RegistroDaBancaNaParticipacao.MaisRestritiva([faltou, presente]).Should().Be(SituacaoParaRemarcar.Impedida);
    }

    [Theory(DisplayName = "Alterar a sessão pede o motivo só quando ela o exige")]
    [InlineData(SituacaoParaRemarcar.Livre, false, new string[0])]
    [InlineData(SituacaoParaRemarcar.Livre, true, new[] { Motivo })]
    [InlineData(SituacaoParaRemarcar.ExigeMotivo, false, new[] { Motivo })]
    [InlineData(SituacaoParaRemarcar.ExigeMotivo, true, new string[0])]
    [InlineData(SituacaoParaRemarcar.Impedida, false, new[] { Impedida })]
    [InlineData(SituacaoParaRemarcar.Impedida, true, new[] { Impedida })]
    public void Alterar_PorSituacao(SituacaoParaRemarcar situacao, bool informado, string[] recusas) =>
        Alterar(OutroDia(), new(situacao, informado)).Errors
            .Select(static recusa => recusa.Error.Code).Should().Equal(recusas);

    [Fact]
    public void Alterar_ComVariasRecusas_SomaOMotivoAsDoPeriodoEDoLocal()
    {
        DateTimeOffset passado = Agora.AddDays(-1);
        Alterar(new SessaoAgendadaBuilder().Presencial("Sala\0 2").Das(passado, passado), new(SituacaoParaRemarcar.ExigeMotivo, false))
            .Errors.Select(Resumo).Should().Equal(
                ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
                ("local", SessaoDaBancaErrorCodes.AcessoInvalido), (CampoDoMotivo, Motivo));
    }

    [Fact]
    public void Alterar_SemMudarPeriodo_ComMotivoSomaRecusaDoLocal()
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Sala\0 2").Pedida();
        _origem.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, true), [], DepoisDoTermino)
            .Errors.Select(Resumo).Should().Equal(("local", SessaoDaBancaErrorCodes.AcessoInvalido), (CampoDoMotivo, Motivo));
    }

    [Fact]
    public void Alterar_PeriodoIncompleto_ComMotivo_NaoDecideSeEleCabe()
    {
        FieldError ausente = new("inicio", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o início."));
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Sala\0 2").Das(null, Termino).Pedida();
        _origem.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, true), [ausente], DepoisDoTermino)
            .Errors.Select(Resumo).Should().Equal(("inicio", CodigosDeValidacao.Obrigatorio), ("local", SessaoDaBancaErrorCodes.AcessoInvalido));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Alterar_SoLocalValido_RecusaMotivoQuandoInformado(bool informado)
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Outra sala").Pedida();
        Result<AlteracaoConferida> resultado = _origem.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, informado), [], DepoisDoTermino);
        (string? Campo, string Codigo)[] esperados = informado ? [(CampoDoMotivo, Motivo)] : [];
        resultado.Errors.Select(Resumo).Should().Equal(esperados);
        resultado.IsSuccess.Should().Be(!informado);
    }

    [Fact]
    public void Alterar_SemMudancaComMotivo_DevolveAmbasAsRecusas()
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial().Pedida();
        _origem.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, true), [], DepoisDoTermino)
            .Errors.Select(Resumo).Should().Equal((null, SessaoDaBancaErrorCodes.SemAlteracao), (CampoDoMotivo, Motivo));
    }

    [Fact]
    public void Alterar_PeriodoInvalidoDiferente_MantemConferenciaDaRemarcacao()
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial().Das(Agora, Agora).Pedida();
        _origem.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, false), [], DepoisDoTermino)
            .Errors.Select(Resumo).Should().Equal(("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido),
                ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido), (CampoDoMotivo, Motivo));
    }

    [Fact]
    public void Alterar_PeriodoIncompleto_NaoDecideSeExigeMotivo()
    {
        FieldError ausente = new("inicio", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o início."));
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Sala\0 2").Das(null, Termino).Pedida();
        _origem.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, false), [ausente], DepoisDoTermino)
            .Errors.Select(Resumo).Should().Equal(("inicio", CodigosDeValidacao.Obrigatorio), ("local", SessaoDaBancaErrorCodes.AcessoInvalido));
    }

    [Fact]
    public void Alterar_DuranteASessao_ComTodasAsRecusasIndependentes_DevolveNaOrdem()
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Sala\0 2").Das(Agora, Agora).Pedida();
        _origem.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, false), [], Inicio).Errors.Select(Resumo)
            .Should().Equal(("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
                ("local", SessaoDaBancaErrorCodes.AcessoInvalido), (null, SessaoDaBancaErrorCodes.JaIniciada), (CampoDoMotivo, Motivo));
    }

    [Fact]
    public void Alterar_ComOMotivoExigido_GuardaNaAlteracaoENaoSeGravaSemEle()
    {
        AlteracaoConferida conferida = Alterar(OutroDia(), new(SituacaoParaRemarcar.ExigeMotivo, true)).Value!;
        FluentActions.Invoking(() => _origem.Alterar(conferida, null, Autor, [])).Should().Throw<InvalidOperationException>();
        _origem.Alterar(conferida, Cifrado, Autor, []).MotivoDaRemarcacao.Should().Be(Cifrado);
    }

    [Fact]
    public void Alterar_SemExigencia_NaoGuardaOMotivoRecebido() =>
        _origem.Alterar(Alterar(OutroDia(), SemRegistro).Value!, Cifrado, Autor, [])
            .MotivoDaRemarcacao.Should().BeNull();

    [Fact]
    public void Incluir_QuemTemPresenca_PedeOMotivoPorUltimo()
    {
        AvaliacaoNaAgenda presente = Com(0, SituacaoParaRemarcar.ExigeMotivo);
        AvaliacaoNaAgenda faltou = Com(1, SituacaoParaRemarcar.Impedida);
        Incluir([presente, faltou], informado: false).Errors.Select(Resumo).Should().Equal(
            ("participantes[1].participacaoAnteriorId", Impedida), (CampoDoMotivo, Motivo));
        Incluir([presente, faltou], informado: true).Errors.Select(Resumo).Should().Equal(
            ("participantes[1].participacaoAnteriorId", Impedida));
    }

    [Fact]
    public void Incluir_SemNinguemComRegistro_RecusaOMotivo() =>
        Incluir([Com(0, SituacaoParaRemarcar.Livre), Avaliacao()], informado: true).Errors.Select(Resumo)
            .Should().Equal((CampoDoMotivo, Motivo));

    [Fact(DisplayName = "Sem saber a situação de todas as pessoas, o motivo não é dado como indevido")]
    public void Incluir_ComPessoaDesconhecida_NaoDizQueOMotivoNaoCabe()
    {
        AvaliacaoNaAgenda livre = Com(0, SituacaoParaRemarcar.Livre);
        Destino().ConferirInclusao(new([Pedido(livre), new(Guid.NewGuid(), null)], true), [livre], RegrasCompletas, [], [], DepoisDoTermino)
            .Errors.Select(Resumo).Should().Equal(("participantes[1].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada));
        Destino().ConferirInclusao(new([new(livre.ConvocacaoId, null)], true), [livre], RegrasCompletas, [], [], DepoisDoTermino)
            .Errors.Select(Resumo).Should().Equal(
                ("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou));
        FieldError daQuantidade = new("participantes", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe uma pessoa."));
        Destino().ConferirInclusao(new([], true), null, RegrasCompletas, [], [daQuantidade], DepoisDoTermino).Errors
            .Should().Equal(daQuantidade);
    }

    [Fact]
    public void Incluir_QuemJaEstaNaSessao_NaoPedeOMotivo() =>
        _origem.ConferirInclusao(SemMotivo([Pedido(Com(0, SituacaoParaRemarcar.ExigeMotivo))]),
                [Com(0, SituacaoParaRemarcar.ExigeMotivo)], RegrasCompletas, [], [], Agora)
            .Errors.Select(static recusa => recusa.Error.Code).Should().NotContain(Motivo);

    [Fact]
    public void Incluir_GuardaOMotivoSoEmQuemOExige()
    {
        AvaliacaoNaAgenda presente = Com(0, SituacaoParaRemarcar.ExigeMotivo);
        AvaliacaoNaAgenda livre = Com(1, SituacaoParaRemarcar.Livre);
        SessaoAgendada destino = Destino();
        InclusaoConferida conferida = destino.ConferirInclusao(
            new([Pedido(presente), Pedido(livre)], true), [presente, livre], RegrasCompletas, [], [], DepoisDoTermino).Value!;

        FluentActions.Invoking(() => Destino().Incluir(conferida, Cifrado, Autor)).Should().Throw<InvalidOperationException>();
        destino.Incluir(conferida, Cifrado, Autor).Select(static entra => entra.MotivoDaRemarcacao).Should().Equal(Cifrado, null);
    }

    [Fact]
    public void Agendar_QuemTemPresenca_PedeOMotivoEGuardaNaParticipacao()
    {
        AvaliacaoNaAgenda presente = Com(0, SituacaoParaRemarcar.ExigeMotivo);
        SessaoAgendadaBuilder cenario = new SessaoAgendadaBuilder().Presencial().Das(Inicio.AddDays(1), Termino.AddDays(1));

        Agendar(cenario, presente, informado: false).Errors.Select(Resumo).Should().Equal((CampoDoMotivo, Motivo));
        SessaoAgendada.Agendar(Agendar(cenario, presente, informado: true).Value!, Cifrado, Autor)
            .Participantes.Single().MotivoDaRemarcacao.Should().Be(Cifrado);
    }

    [Fact]
    public void Acoes_DizemSeOPedidoPrecisaDoMotivo()
    {
        _origem.RemarcarPessoa(SituacaoParaRemarcar.ExigeMotivo, DepoisDoTermino).ExigeMotivoDaRemarcacao.Should().BeTrue();
        _origem.RemarcarPessoa(SituacaoParaRemarcar.ExigeMotivo, Inicio).ExigeMotivoDaRemarcacao.Should().BeFalse();
        _origem.RemarcarPessoa(SituacaoParaRemarcar.Impedida, DepoisDoTermino).ExigeMotivoDaRemarcacao.Should().BeFalse();
        AcoesDaSessao acoes = _origem.Acoes([], PrimeiroDia, SituacaoParaRemarcar.ExigeMotivo, DepoisDoTermino);
        acoes.AlterarHorario.ExigeMotivoDaRemarcacao.Should().BeTrue();
        acoes.PassarParticipantes.ExigeMotivoDaRemarcacao.Should().BeFalse();
    }

    [Fact(DisplayName = "As mensagens não dizem o que a banca registrou")]
    public void Mensagens_NaoCitamPresencaNemFalta()
    {
        string[] mensagens =
        [
            SessaoDaBancaErrors.RemarcacaoDaPessoaImpedida().Message, SessaoDaBancaErrors.RemarcacaoDaSessaoImpedida().Message,
            SessaoDaBancaErrors.MotivoDaRemarcacaoAusente().Message, SessaoDaBancaErrors.MotivoDaRemarcacaoIndevido().Message,
        ];
        mensagens.Should().OnlyContain(static mensagem =>
            !mensagem.Contains("falta", StringComparison.OrdinalIgnoreCase) && !mensagem.Contains("presen", StringComparison.OrdinalIgnoreCase));
    }

    private static SessaoAgendadaBuilder OutroDia() =>
        new SessaoAgendadaBuilder().Presencial("Sala 9").Das(Inicio.AddDays(1), Termino.AddDays(1));

    private static SessaoAgendada Destino() => new SessaoAgendadaBuilder().Presencial().Das(Inicio.AddDays(1), Termino.AddDays(1)).Build();

    private static Result<InclusaoConferida> Incluir(AvaliacaoNaAgenda[] avaliacoes, bool informado) =>
        Destino().ConferirInclusao(
            new([.. avaliacoes.Select(Pedido)], informado), avaliacoes, RegrasCompletas, [], [], DepoisDoTermino);

    private static Result<AgendamentoConferido> Agendar(SessaoAgendadaBuilder cenario, AvaliacaoNaAgenda avaliacao, bool informado) =>
        SessaoAgendada.ConferirAgendamento(
            Banca, cenario.Pedida(), new([Pedido(avaliacao)], informado), [avaliacao], cenario.Regras(), [], DepoisDoTermino);

    private AvaliacaoNaAgenda Com(int posicao, SituacaoParaRemarcar situacao) =>
        _marcadas[posicao] with { ParticipacaoVigente = _marcadas[posicao].ParticipacaoVigente! with { ParaRemarcar = situacao } };

    private Result<AlteracaoConferida> Alterar(SessaoAgendadaBuilder pedido, RemarcacaoDaSessao remarcacao) =>
        _origem.ConferirAlteracao(pedido.Pedida(), RegrasCompletas, remarcacao, [], DepoisDoTermino);

    private static (string? Campo, string Codigo) Resumo(FieldError recusa) => (recusa.Field, recusa.Error.Code);
}
