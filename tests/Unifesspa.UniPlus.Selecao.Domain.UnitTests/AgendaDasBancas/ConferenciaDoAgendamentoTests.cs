namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class ConferenciaDoAgendamentoTests
{
    [Fact]
    public void Conferir_PedidoValido_Aceita() => new SessaoAgendadaBuilder().Conferir().IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_InicioIgualAoMomentoAtual_Recusa() =>
        Recusas(new SessaoAgendadaBuilder().Das(Agora, Termino)).Should().Equal(("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido));

    [Fact]
    public void Conferir_TerminoIgualAoInicio_Recusa() =>
        Recusas(new SessaoAgendadaBuilder().Das(Inicio, Inicio)).Should().Equal(("termino", SessaoDaBancaErrorCodes.PeriodoInvalido));

    [Fact]
    public void Conferir_TerminoRecusado_AindaConfereOPrimeiroDia()
    {
        DateTimeOffset vespera = InstanteEmBelem.Em(2027, 2, 2, 9);
        Recusas(new SessaoAgendadaBuilder().Das(vespera, vespera)).Should().Equal(
            ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido), ("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
    }

    [Fact]
    public void Conferir_AntesDoPrimeiroDia_RecusaDizendoODia()
    {
        Result<AgendamentoConferido> resultado = new SessaoAgendadaBuilder().Das(InstanteEmBelem.Em(2027, 2, 2, 23, 59), Termino).Conferir();
        resultado.Errors.Should().ContainSingle().Which.Error.Message.Should().Contain("03/02/2027");
    }

    [Fact]
    public void Conferir_MeiaNoiteDoPrimeiroDia_Aceita() =>
        new SessaoAgendadaBuilder().Das(InstanteEmBelem.Em(2027, 2, 3), Termino).Conferir().IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_SemFormaDeclarada_RecusaSemCampoENaoConfereOAcessoNemAQuantidadeDePessoas()
    {
        SessaoAgendadaBuilder pedido = new SessaoAgendadaBuilder().SemFormaDeclarada().ComLocal(Local).Com(Avaliacao(), Avaliacao());
        Recusas(pedido).Should().Equal((null, SessaoDaBancaErrorCodes.FormaNaoDeclarada));
    }

    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void Conferir_TamanhoDoLocal_RespeitaOLimite(int tamanho, bool aceito) =>
        new SessaoAgendadaBuilder().Presencial(new string('a', tamanho)).Conferir().IsSuccess.Should().Be(aceito);

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("Sala\03")]
    public void Conferir_PresencialSemLocalValido_Recusa(string? local) =>
        Recusas(new SessaoAgendadaBuilder().Presencial(local)).Should().Equal(("local", SessaoDaBancaErrorCodes.AcessoInvalido));

    [Fact]
    public void Conferir_VideoconferenciaComLocal_Recusa() =>
        Recusas(new SessaoAgendadaBuilder().ComLocal(Local)).Should().Equal(("local", SessaoDaBancaErrorCodes.AcessoInvalido));

    [Fact]
    public void Conferir_ConvocacaoDeOutraBancaOuChamada_RecusaCadaUmaNaPosicaoDela()
    {
        AvaliacaoNaAgenda deOutraBanca = Avaliacao() with { BancaId = Guid.NewGuid() };
        AvaliacaoNaAgenda deOutraChamada = Avaliacao() with { ChamadaId = Guid.NewGuid() };
        Recusas(new SessaoAgendadaBuilder().Presencial().Com(Avaliacao(), deOutraBanca, deOutraChamada)).Should().Equal(
            ("participantes[1].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada),
            ("participantes[2].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada));
    }

    [Fact]
    public void Conferir_VideoconferenciaComDuasPessoas_Recusa() =>
        Recusas(new SessaoAgendadaBuilder().Com(Avaliacao(), Avaliacao()))
            .Should().Equal(("participantes", SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas));

    [Fact]
    public void Conferir_ConvocacaoRepetida_RecusaSoARepeticaoEContaUmaPessoa()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        ParticipantePedido pedido = Pedido(avaliacao);
        new SessaoAgendadaBuilder().Com(avaliacao).Conferir([pedido, pedido]).Errors.Select(Resumo)
            .Should().Equal(("participantes[1].convocacaoId", CodigosDeValidacao.Regra));
    }

    [Fact]
    public void Conferir_QuantidadeRecusada_ConfereSoARepeticaoDepoisDaRecusaRecebida()
    {
        ParticipantePedido pedido = new(Guid.NewGuid(), null);
        FieldError daQuantidade = new("participantes", new DomainError(CodigosDeValidacao.Tamanho, "Quantidade acima do limite."));
        SessaoAgendadaBuilder cenario = new();
        SessaoAgendada.ConferirAgendamento(Banca, cenario.Pedida(), SemMotivo([pedido, pedido]), null, cenario.Regras(), [daQuantidade], Agora)
            .Errors.Select(Resumo).Should().Equal(("participantes", CodigosDeValidacao.Tamanho), ("participantes[1].convocacaoId", CodigosDeValidacao.Regra));
    }

    [Fact]
    public void Conferir_ChamadaDesconhecida_RecusaCadaPessoaENaoConfereOQueDependeDela()
    {
        ParticipantePedido[] pedidos = [new(Guid.NewGuid(), null), new(Guid.NewGuid(), null)];
        SessaoPedida pedida = new SessaoAgendadaBuilder().ComLocal(Local).Pedida();
        SessaoAgendada.ConferirAgendamento(Banca, pedida, SemMotivo(pedidos), [], null, [], Agora).Errors.Select(Resumo).Should().Equal(
            ("participantes[0].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada),
            ("participantes[1].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada));
    }

    [Fact]
    public void Conferir_SemInicio_DevolveARecusaRecebidaEAsQueNaoDependemDele()
    {
        FieldError semInicio = new("inicio", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o início."));
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        SessaoAgendadaBuilder cenario = new SessaoAgendadaBuilder().Das(null, Termino).ComLocal(Local);
        SessaoAgendada.ConferirAgendamento(Banca, cenario.Pedida(), SemMotivo([Pedido(avaliacao)]), [avaliacao], cenario.Regras(), [semInicio], Agora)
            .Errors.Select(Resumo).Should().Equal(("inicio", CodigosDeValidacao.Obrigatorio), ("local", SessaoDaBancaErrorCodes.AcessoInvalido));
    }

    [Fact]
    public void Conferir_VariasConferenciasIndependentes_DevolveTodasNaOrdem()
    {
        AvaliacaoNaAgenda deOutraBanca = Avaliacao() with { BancaId = Guid.NewGuid() };
        AvaliacaoNaAgenda comSessao = Avaliacao(Marcada());
        DateTimeOffset vespera = InstanteEmBelem.Em(2027, 2, 2, 9);
        SessaoAgendadaBuilder cenario = new SessaoAgendadaBuilder().Das(vespera, vespera).ComLocal(Local)
            .Com(deOutraBanca, comSessao);
        cenario.Conferir([Pedido(deOutraBanca), Pedido(deOutraBanca), new(comSessao.ConvocacaoId, null)]).Errors.Select(Resumo).Should().Equal(
            ("participantes[1].convocacaoId", CodigosDeValidacao.Regra),
            ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
            ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
            ("participantes[0].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada),
            ("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
            ("participantes", SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas),
            ("participantes[2].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou));
    }

    [Fact]
    public void Conferir_SemRecusaESemRegras_LancaPorErroDeProgramacao()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        Action conferir = () => SessaoAgendada.ConferirAgendamento(
            Banca, new SessaoAgendadaBuilder().Pedida(), SemMotivo([Pedido(avaliacao)]), [avaliacao], null, [], Agora);
        conferir.Should().Throw<ArgumentNullException>().WithParameterName("regras");
    }

    [Fact]
    public void Conferir_SemParticipanteESemARecusaDele_LancaPorErroDeProgramacao()
    {
        Action conferir = () => new SessaoAgendadaBuilder().Com().Conferir();
        conferir.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Conferir_PeriodoIncompletoSemARecusaDele_LancaPorErroDeProgramacao()
    {
        Action conferir = () => new SessaoAgendadaBuilder().Das(Inicio, null).Conferir();
        conferir.Should().Throw<ArgumentException>().WithParameterName("pedida");
    }

    [Fact]
    public void Conferir_RecusaDoLocal_NaoCitaOValorEnviado() =>
        new SessaoAgendadaBuilder().ComLocal("Sala reservada").Conferir().Errors.Should().ContainSingle()
            .Which.Error.Message.Should().NotContainEquivalentOf("reservada");

    private static ParticipacaoNaAgenda Marcada()
    {
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = new SessaoAgendadaBuilder().Agendar();
        return new(participantes[0].Id, sessao);
    }

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(SessaoAgendadaBuilder pedido) => pedido.Conferir().Errors.Select(Resumo);

    private static (string? Campo, string Codigo) Resumo(FieldError recusa) => (recusa.Field, recusa.Error.Code);
}
