namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class ConferenciaDasPresencasTests
{
    private static readonly (string? Campo, string Codigo)[] RecusasNaSessaoIniciada =
    [
        (null, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado),
        ("registros[4].situacao", CodigosDeValidacao.Obrigatorio),
        ("registros[2].participacaoId", CodigosDeValidacao.Regra),
        ("registros[3].participacaoId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
        ("registros[5]", SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
        ("registros[6]", SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
        ("registros[7]", SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
        ("registros[1].situacao", SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia),
        ("registros[5].situacao", SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia),
        ("registros[6].situacao", SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia),
        ("registros[1].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto),
        ("registros[5].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto),
        ("registros[5].situacao", AvaliacaoDaConvocacaoErrorCodes.JaConcluida),
        ("registros[6].situacao", AvaliacaoDaConvocacaoErrorCodes.JaConcluida),
        ("registros[5].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
        ("registros[6].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
        ("registros[7].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
        ("registros[0]", SessaoDaBancaErrorCodes.PresencaSemAlteracao),
        ("justificativaDaCorrecao", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida),
    ];

    private readonly PresencasDeTeste _presencas = new(pessoas: 6);

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(60 * 24)]
    public void Conferir_APartirDoInicio_Aceita(int minutosDepoisDoInicio) =>
        _presencas.Conferir([_presencas.Presente(), _presencas.Falta(1)], agora: Inicio.AddMinutes(minutosDepoisDoInicio)).IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_AntesDoInicio_Recusa() =>
        Recusas(_presencas.Conferir([_presencas.Presente()], agora: Inicio.AddMicroseconds(-1)))
            .Should().Equal((null, SessaoDaBancaErrorCodes.AindaNaoComecou));

    [Fact]
    public void Conferir_ResultadoPublicado_Recusa() =>
        Recusas(_presencas.Conferir([_presencas.Presente()], resultadoPublicado: true))
            .Should().Equal((null, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado));

    [Fact(DisplayName = "Todas as recusas independentes saem no mesmo pedido, na ordem do contrato")]
    public void Conferir_TodasAsRecusasIndependentes_DevolveASequenciaInteira()
    {
        _presencas.Registrar(_presencas.Presente(0), _presencas.Presente(1));
        FieldError[] doPedido = [new("registros[4].situacao", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a situação."))];
        Recusas(_presencas.Conferir(TodasErradas(), agora: Inicio.AddDays(-1), resultadoPublicado: true, doPedido: doPedido)).Should().Equal(
            (null, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado),
            (null, SessaoDaBancaErrorCodes.AindaNaoComecou),
            ("registros[4].situacao", CodigosDeValidacao.Obrigatorio),
            ("registros[2].participacaoId", CodigosDeValidacao.Regra),
            ("registros[3].participacaoId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
            ("registros[5].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
            ("registros[6].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
            ("registros[7].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido),
            ("registros[0]", SessaoDaBancaErrorCodes.PresencaSemAlteracao),
            ("justificativaDaCorrecao", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida));
    }

    [Fact(DisplayName = "A falta espera o início mais a tolerância; a presença é aceita desde o início")]
    public void Conferir_FaltaDentroDaTolerancia_RecusaSoAFalta()
    {
        _presencas.Tolerancia = 15;
        PresencaPedida[] pedidas = [_presencas.Presente(0), _presencas.Falta(1)];

        Recusas(_presencas.Conferir(pedidas, agora: Inicio)).Should().Equal(("registros[1].situacao", SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia));
        Recusas(_presencas.Conferir(pedidas, agora: Inicio.AddMinutes(15).AddMicroseconds(-1)))
            .Should().Equal(("registros[1].situacao", SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia));
        _presencas.Conferir(pedidas, agora: Inicio.AddMinutes(15)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Conferir_SessaoQueNaoComecou_NaoConfereATolerancia()
    {
        _presencas.Tolerancia = 15;

        Recusas(_presencas.Conferir([_presencas.Falta()], agora: Inicio.AddMicroseconds(-1)))
            .Should().Equal((null, SessaoDaBancaErrorCodes.AindaNaoComecou));
    }

    [Fact]
    public void Conferir_CorrecaoDePresencaParaFaltaDentroDaTolerancia_Recusa()
    {
        _presencas.Registrar(_presencas.Presente());
        _presencas.Tolerancia = 15;

        Recusas(_presencas.Conferir([_presencas.Falta()], justificada: true))
            .Should().Equal(("registros[0].situacao", SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia));
    }

    [Fact(DisplayName = "Depois de prorrogado o envio, não há registro novo, mas quem já tem registro o corrige")]
    public void Conferir_SessaoAntesDoDiaPermitido_RecusaSoQuemNaoTemRegistro()
    {
        _presencas.Registrar(_presencas.Presente(0));
        _presencas.DiaPermitido = PrimeiroDiaDepoisDe(Inicio);

        Recusas(_presencas.Conferir([_presencas.Falta(0), _presencas.Presente(1), _presencas.Falta(2)], justificada: true)).Should().Equal(
            ("registros[1]", SessaoDaBancaErrorCodes.AntesDoDiaPermitido), ("registros[2]", SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
        _presencas.Conferir([_presencas.Falta(0)], justificada: true).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "As recusas do momento da sessão saem junto das demais, depois das de participação e antes das do motivo")]
    public void Conferir_DentroDaToleranciaEAntesDoDiaPermitido_DevolveASequenciaInteira()
    {
        _presencas.Registrar(_presencas.Presente(0), _presencas.Presente(1));
        (_presencas.Tolerancia, _presencas.DiaPermitido) = (15, PrimeiroDiaDepoisDe(Inicio));
        _presencas.ComVoto.UnionWith([1, 2, 4]);
        _presencas.ComParecer.UnionWith([2, 3]);
        FieldError[] doPedido = [new("registros[4].situacao", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a situação."))];

        Recusas(_presencas.Conferir(TodasErradas(), resultadoPublicado: true, doPedido: doPedido)).Should().Equal(RecusasNaSessaoIniciada);
    }

    [Fact]
    public void Conferir_FaltaDeQuemTemVoto_RecusaSoAFalta()
    {
        _presencas.ComVoto.UnionWith([0, 1]);

        Recusas(_presencas.Conferir([_presencas.Falta(0), _presencas.Presente(1), _presencas.Falta(2)]))
            .Should().Equal(("registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
    }

    [Fact]
    public void Conferir_FaltaDeQuemTemParecerAntesDeQuemTemVoto_RecusaNaOrdemDasEntradas()
    {
        _presencas.ComParecer.Add(0);
        _presencas.ComVoto.Add(1);

        Recusas(_presencas.Conferir([_presencas.Falta(0), _presencas.Falta(1)])).Should().Equal(
            ("registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaConcluida),
            ("registros[1].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
    }

    [Fact]
    public void Conferir_CorrecaoParaFaltaDeQuemTemParecer_RecusaComOTextoDaFalta()
    {
        _presencas.Registrar(_presencas.Presente());
        _presencas.ComParecer.Add(0);

        _presencas.Conferir([_presencas.Falta()], justificada: true).Errors.Should().ContainSingle()
            .Which.Should().Be(new FieldError("registros[0].situacao", AvaliacaoDaConvocacaoErrors.JaConcluidaNaFalta()));
    }

    private PresencaPedida[] TodasErradas() =>
    [
        _presencas.Presente(0), _presencas.Falta(1), _presencas.Falta(1),
        _presencas.Presente() with { ParticipacaoId = Guid.NewGuid() }, new(null, null, null),
        _presencas.Falta(2) with { MotivoId = null }, _presencas.Falta(3, Guid.NewGuid()),
        _presencas.Presente(4) with { MotivoId = PresencasDeTeste.Motivo },
    ];

    [Fact]
    public void Conferir_FaltaIgualAJaLancada_RecusaSemPedirAJustificativa()
    {
        _presencas.Registrar(_presencas.Falta());
        Recusas(_presencas.Conferir([_presencas.Falta()])).Should().Equal(("registros[0]", SessaoDaBancaErrorCodes.PresencaSemAlteracao));
        Recusas(_presencas.Conferir([_presencas.Falta()], justificada: true)).Should().Equal(("registros[0]", SessaoDaBancaErrorCodes.PresencaSemAlteracao));
    }

    [Fact]
    public void Conferir_FaltaComOutroMotivo_ECorrecaoEPedeAJustificativa()
    {
        _presencas.Registrar(_presencas.Falta());
        PresencaPedida comOutro = _presencas.Falta(motivo: PresencasDeTeste.OutroMotivo);
        Recusas(_presencas.Conferir([comOutro])).Should().Equal(("justificativaDaCorrecao", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida));
        _presencas.Conferir([comOutro], justificada: true).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Conferir_FaltaSemMotivoOndeJaHaFalta_NaoSabeSeCorrige() =>
        Recusas(ComFaltaJaLancada().Conferir([_presencas.Falta() with { MotivoId = null }]))
            .Should().Equal(("registros[0].motivoId", SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido));

    [Fact]
    public void Conferir_JustificativaSemNenhumaCorrecao_Recusa()
    {
        Result<PresencasConferidas> conferidas = _presencas.Conferir([_presencas.Presente(0), _presencas.Falta(1)], justificada: true);
        conferidas.Errors.Should().ContainSingle().Which.Error.Should().Be(SessaoDaBancaErrors.JustificativaSemCorrecao());
    }

    [Fact]
    public void Conferir_JustificativaComPessoaQueSaiuDaSessao_NaoDizQueSobra() =>
        Recusas(_presencas.Conferir([new(Guid.NewGuid(), _presencas.Presente().Situacao, null)], justificada: true))
            .Should().Equal(("registros[0].participacaoId", SessaoDaBancaErrorCodes.ParticipacaoMudou));

    [Fact]
    public void Conferir_CorrecaoJuntoDePrimeiroRegistro_AceitaComJustificativa()
    {
        _presencas.Registrar(_presencas.Falta());
        _presencas.Conferir([_presencas.Presente(0), _presencas.Presente(1)], justificada: true).IsSuccess.Should().BeTrue();
    }

    private PresencasDeTeste ComFaltaJaLancada()
    {
        _presencas.Registrar(_presencas.Falta());
        return _presencas;
    }

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result<PresencasConferidas> conferidas) =>
        conferidas.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code));
}
