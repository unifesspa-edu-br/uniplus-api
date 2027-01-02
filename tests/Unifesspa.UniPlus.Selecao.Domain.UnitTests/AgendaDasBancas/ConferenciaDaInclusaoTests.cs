namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class ConferenciaDaInclusaoTests
{
    [Fact]
    public void Conferir_PresencialComPessoaNova_Aceita() =>
        Conferir(new SessaoAgendadaBuilder().Presencial().Build(), [Avaliacao()], [Guid.NewGuid()]).IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_SessaoQueComecaAgora_RecusaEInterrompeTudo()
    {
        FieldError daQuantidade = new("participantes", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe ao menos uma convocação."));
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        sessao.ConferirInclusao(SemMotivo([]), null, RegrasCompletas, [], [daQuantidade], Inicio).Errors.Select(Resumo)
            .Should().Equal((null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact]
    public void Conferir_VideoconferenciaQueJaTeveOutraConvocacao_Recusa() =>
        Recusas(new SessaoAgendadaBuilder().Build(), [Avaliacao()], [Guid.NewGuid()])
            .Should().Equal(("participantes", SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas));

    [Fact]
    public void Conferir_MesmaConvocacaoQueVoltaComOutraAvaliacao_Aceita()
    {
        AvaliacaoNaAgenda avaliacaoNova = Avaliacao();
        Conferir(new SessaoAgendadaBuilder().Build(), [avaliacaoNova], [avaliacaoNova.ConvocacaoId, avaliacaoNova.ConvocacaoId]).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Conferir_EnvioProrrogado_RecusaSemCampo()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        sessao.ConferirInclusao(SemMotivo([Pedido(avaliacao)]), [avaliacao], RegrasCompletas with { PrimeiroDia = PrimeiroDiaDepoisDe(Inicio) }, [], [], Agora).Errors.Select(Resumo)
            .Should().Equal((null, SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
    }

    [Fact]
    public void Conferir_QuantidadeRecusada_AindaConfereARepeticaoEOPrimeiroDia()
    {
        FieldError daQuantidade = new("participantes", new DomainError(CodigosDeValidacao.Tamanho, "Quantidade acima do limite."));
        ParticipantePedido pedido = new(Guid.NewGuid(), null);
        new SessaoAgendadaBuilder().Build().ConferirInclusao(SemMotivo([pedido, pedido]), null, RegrasCompletas with { PrimeiroDia = PrimeiroDiaDepoisDe(Inicio) }, [Guid.NewGuid()], [daQuantidade], Agora)
            .Errors.Select(Resumo).Should().Equal(("participantes", CodigosDeValidacao.Tamanho),
                ("participantes[1].convocacaoId", CodigosDeValidacao.Regra), (null, SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
    }

    [Fact]
    public void Conferir_ParticipacaoCitadaPorQuemNaoTemSessao_RecusaPorTerMudado()
    {
        AvaliacaoNaAgenda semSessao = Avaliacao();
        new SessaoAgendadaBuilder().Presencial().Build()
            .ConferirInclusao(SemMotivo([new(semSessao.ConvocacaoId, Guid.NewGuid())]), [semSessao], RegrasCompletas, [], [], Agora).Errors.Select(Resumo)
            .Should().Equal(("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou));
    }

    [Fact]
    public void Conferir_ParticipacaoCitadaQueNaoEAVigente_RecusaPorTerMudadoENaoConfereAOrigem()
    {
        (SessaoAgendada destino, AvaliacaoNaAgenda avaliacao) = DestinoEPessoaDeOutraSessao();
        destino.ConferirInclusao(SemMotivo([new(avaliacao.ConvocacaoId, Guid.NewGuid())]), [avaliacao], RegrasCompletas, [], [], Inicio).Errors.Select(Resumo)
            .Should().Equal(("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(30, false)]
    [InlineData(31, true)]
    public void Conferir_SessaoDeOrigem_SoRecusaDuranteElaInclusiveNosExtremos(int minutosDepoisDoInicioDaOrigem, bool aceita)
    {
        (SessaoAgendada destino, AvaliacaoNaAgenda avaliacao) = DestinoEPessoaDeOutraSessao();
        Result<InclusaoConferida> resultado = destino.ConferirInclusao(
            SemMotivo([Pedido(avaliacao)]), [avaliacao], RegrasCompletas, [], [], Inicio.AddMinutes(minutosDepoisDoInicioDaOrigem));
        resultado.Errors.Select(Resumo).Should().Equal(
            aceita ? [] : [("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipanteIndisponivel)]);
    }

    [Fact]
    public void Conferir_PessoaQueJaEstaNoDestino_Recusa()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = new SessaoAgendadaBuilder().Com(avaliacao).Agendar();
        AvaliacaoNaAgenda noDestino = avaliacao with { ParticipacaoVigente = new(participantes[0].Id, sessao) };
        Recusas(sessao, [noDestino], [avaliacao.ConvocacaoId])
            .Should().Equal(("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipanteIndisponivel));
    }

    [Fact]
    public void Conferir_VariasConferenciasIndependentes_DevolveTodasNaOrdem()
    {
        (_, AvaliacaoNaAgenda emAndamento) = DestinoEPessoaDeOutraSessao();
        AvaliacaoNaAgenda deOutraChamada = Avaliacao() with { ChamadaId = Guid.NewGuid() };
        AvaliacaoNaAgenda semSessao = Avaliacao();
        SessaoAgendada destino = new SessaoAgendadaBuilder().Das(Inicio.AddDays(1), Termino.AddDays(1)).Build();
        ParticipantePedido[] pedidos = [Pedido(emAndamento), Pedido(emAndamento), Pedido(deOutraChamada), new(semSessao.ConvocacaoId, Guid.NewGuid())];
        destino.ConferirInclusao(SemMotivo(pedidos), [emAndamento, deOutraChamada, semSessao], RegrasCompletas with { PrimeiroDia = PrimeiroDiaDepoisDe(Inicio.AddDays(1)) }, [], [], Inicio)
            .Errors.Select(Resumo).Should().Equal(
                ("participantes[1].convocacaoId", CodigosDeValidacao.Regra),
                ("participantes[2].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada),
                (null, SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
                ("participantes", SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas),
                ("participantes[3].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
                ("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipanteIndisponivel));
    }

    private static (SessaoAgendada Destino, AvaliacaoNaAgenda Avaliacao) DestinoEPessoaDeOutraSessao()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        (SessaoAgendada origem, IReadOnlyList<ParticipanteDaSessao> participantes) = new SessaoAgendadaBuilder().Com(avaliacao).Agendar();
        SessaoAgendada destino = new SessaoAgendadaBuilder().Das(Inicio.AddDays(1), Termino.AddDays(1)).Build();
        return (destino, avaliacao with { ParticipacaoVigente = new(participantes[0].Id, origem) });
    }

    private static Result<InclusaoConferida> Conferir(SessaoAgendada sessao, AvaliacaoNaAgenda[] avaliacoes, Guid[] jaParticiparam) =>
        sessao.ConferirInclusao(SemMotivo([.. avaliacoes.Select(Pedido)]), avaliacoes, RegrasCompletas, jaParticiparam, [], Agora);

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(SessaoAgendada sessao, AvaliacaoNaAgenda[] avaliacoes, Guid[] jaParticiparam) =>
        Conferir(sessao, avaliacoes, jaParticiparam).Errors.Select(Resumo);

    private static (string? Campo, string Codigo) Resumo(FieldError recusa) => (recusa.Field, recusa.Error.Code);
}
