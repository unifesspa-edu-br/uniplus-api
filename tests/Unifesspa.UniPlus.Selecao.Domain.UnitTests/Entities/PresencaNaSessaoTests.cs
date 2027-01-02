namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class PresencaNaSessaoTests
{
    private readonly PresencasDeTeste _presencas = new(pessoas: 2);

    [Theory]
    [InlineData(SituacaoDaPresenca.Falta, false)]
    [InlineData(SituacaoDaPresenca.Presente, true)]
    [InlineData((SituacaoDaPresenca)0, false)]
    public void RestaurarSituacao_CombinacaoInvalida_RecusaSemAlterarRegistro(SituacaoDaPresenca situacao, bool temMotivo)
    {
        PresencaNaSessao registro = _presencas.Registrar(_presencas.Presente()).Single();
        Action restaurar = () => registro.RestaurarSituacao(situacao, temMotivo ? Guid.CreateVersion7() : null);
        restaurar.Should().Throw<InvalidOperationException>();
        (registro.Situacao, registro.MotivoId).Should().Be((SituacaoDaPresenca.Presente, null));
    }

    [Fact]
    public void Registrar_PresencaEFalta_GuardaCadaUmaEQuemRegistrou()
    {
        IReadOnlyList<PresencaNaSessao> registros = _presencas.Registrar(_presencas.Presente(0), _presencas.Falta(1));
        registros.Select(registro => (registro.ParticipacaoId, registro.Situacao, registro.MotivoId)).Should().Equal(
            (_presencas.Participantes[0].Id, SituacaoDaPresenca.Presente, null),
            (_presencas.Participantes[1].Id, SituacaoDaPresenca.Falta, PresencasDeTeste.Motivo));
        registros.Should().OnlyContain(registro => registro.Numero == 1 && registro.NumeroDaRemarcacao == 0 && registro.Justificativa == null
            && registro.RegistradaPorEmissor == Autor.Emissor && registro.RegistradaPorContaId == Autor.ContaId && registro.RegistradaEm == Inicio);
    }

    [Fact(DisplayName = "Lançar e corrigir mudam a versão da sessão, mas não o número do aviso")]
    public void Registrar_ECorrigir_NaoMudaONumeroDoAviso()
    {
        _presencas.Registrar(_presencas.Falta());
        _presencas.Corrigir(_presencas.Presente());
        (_presencas.Sessao.VersaoDaSessao, _presencas.Sessao.NumeroDoAviso, _presencas.Sessao.NumeroDaUltimaAlteracao).Should().Be((3, 1, 0));
    }

    [Fact]
    public void Corrigir_JuntoDePrimeiroRegistro_SoACorrecaoLevaAJustificativa()
    {
        _presencas.Registrar(_presencas.Falta(0));
        _presencas.Corrigir(_presencas.Presente(0), _presencas.Presente(1)).Select(registro => (registro.Numero, registro.Justificativa))
            .Should().Equal((2, PresencasDeTeste.Justificativa), (1, null));
        _presencas.Vigentes().Select(static vigente => vigente.Situacao).Should().Equal(SituacaoDaPresenca.Presente, SituacaoDaPresenca.Presente);
    }

    [Fact(DisplayName = "Mudar a data deixa a presença anterior no histórico, e o registro novo não é correção")]
    public void Alterar_DepoisDaPresenca_ORegistroDeixaDeValerEONumeroContinua()
    {
        _presencas.Registrar(_presencas.Presente());
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial().Das(Inicio.AddDays(1), Termino.AddDays(1)).Pedida();
        RemarcacaoDaSessao comMotivo = new(SituacaoParaRemarcar.ExigeMotivo, true);
        _presencas.Sessao.Alterar(_presencas.Sessao.ConferirAlteracao(pedida, RegrasCompletas, comMotivo, [], Agora).Value!, PresencasDeTeste.Justificativa, Autor, []);
        _presencas.Vigentes().Should().BeEmpty();
        PresencasConferidas conferidas = _presencas.Conferir([_presencas.Presente()], agora: Inicio.AddDays(1)).Value!;
        PresencaNaSessao nova = _presencas.Sessao.RegistrarPresencas(conferidas, justificativa: null, Autor).Single();
        (nova.Numero, nova.NumeroDaRemarcacao, nova.Justificativa).Should().Be((2, 1, null));
    }

    [Fact]
    public void Incluir_OutraPessoa_NaoAfetaAPresenca()
    {
        PresencaNaSessao registro = _presencas.Registrar(_presencas.Presente()).Single();
        AvaliacaoNaAgenda pessoa = Avaliacao();
        InclusaoConferida conferida = _presencas.Sessao.ConferirInclusao(SemMotivo([Pedido(pessoa)]), [pessoa], RegrasCompletas, [], [], Agora).Value!;
        _presencas.Sessao.Incluir(conferida, null, Autor);
        _presencas.Vigentes().Should().ContainSingle().Which.Should().BeSameAs(registro);
    }

    [Fact]
    public void Passar_OutraPessoa_NaoAfetaAPresenca()
    {
        PresencaNaSessao registro = _presencas.Registrar(_presencas.Presente()).Single();
        ParticipanteDaSessao outra = _presencas.Participantes[1];
        AvaliacaoNaAgenda pessoa = Avaliacao() with { AvaliacaoId = outra.AvaliacaoId, ParticipacaoVigente = new(outra.Id, _presencas.Sessao) };
        SessaoAgendada destino = new SessaoAgendadaBuilder().Presencial().Das(Inicio.AddDays(1), Termino.AddDays(1)).Build();
        InclusaoConferida conferida = destino.ConferirInclusao(SemMotivo([Pedido(pessoa)]), [pessoa], RegrasCompletas, [], [], Termino.AddMinutes(1)).Value!;
        destino.Incluir(conferida, null, Autor);
        _presencas.Vigentes().Should().ContainSingle().Which.Should().BeSameAs(registro);
    }

    [Fact]
    public void Registrar_AMesmaConferenciaDuasVezes_LancaPorErroDeProgramacao()
    {
        PresencasConferidas conferidas = _presencas.Conferir([_presencas.Presente()]).Value!;
        _presencas.Sessao.RegistrarPresencas(conferidas, justificativa: null, Autor);
        FluentActions.Invoking(() => _presencas.Sessao.RegistrarPresencas(conferidas, justificativa: null, Autor)).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void RegistrarPresenca_AcaoDaConsulta_TrazAMesmaMensagemDaRecusa()
    {
        SessaoAgendada sessao = _presencas.Sessao;
        sessao.RegistrarPresenca(Situacao(), Inicio).Permitida.Should().BeTrue();
        sessao.RegistrarPresenca(Situacao(), Agora).Motivo.Should().Be(SessaoDaBancaErrors.AindaNaoComecou().Message);
        sessao.RegistrarPresenca(Situacao(resultadoPublicado: true), Agora).Motivo.Should().Be(SessaoDaBancaErrors.ResultadoPublicado().Message);
        sessao.RegistrarFalta(Situacao(), null, Agora).Motivo.Should().Be(SessaoDaBancaErrors.AindaNaoComecou().Message);
    }

    [Theory(DisplayName = "A consulta só permite a falta depois da tolerância, e a presença desde o início")]
    [InlineData(null, 0, true)]
    [InlineData(15, 0, false)]
    [InlineData(15, 14, false)]
    [InlineData(15, 15, true)]
    public void RegistrarFalta_AcaoDaConsulta_EsperaATolerancia(int? tolerancia, int minutos, bool permitida)
    {
        DateTimeOffset agora = Inicio.AddMinutes(minutos);

        AcaoDaSessao falta = _presencas.Sessao.RegistrarFalta(Situacao(), tolerancia, agora);

        falta.Motivo.Should().Be(permitida ? null : SessaoDaBancaErrors.FaltaAntesDaTolerancia().Message);
        _presencas.Sessao.RegistrarPresenca(Situacao(), agora).Permitida.Should().BeTrue();
    }

    [Theory(DisplayName = "Depois de prorrogado o envio, a consulta só permite registrar se já há o que corrigir")]
    [InlineData(false)]
    [InlineData(true)]
    public void Registrar_AcaoDaConsultaAntesDoDiaPermitido_DependeDeHaverRegistro(bool haRegistro)
    {
        PrimeiroDiaPermitido prorrogado = PrimeiroDiaDepoisDe(Inicio);
        SituacaoDaSessaoNoRegistro situacao = new(ResultadoPublicado: false, prorrogado, haRegistro);
        string? motivo = haRegistro ? null : SessaoDaBancaErrors.RegistroAntesDoDiaPermitido(prorrogado.Dia).Message;

        _presencas.Sessao.RegistrarPresenca(situacao, Inicio).Motivo.Should().Be(motivo);
        _presencas.Sessao.RegistrarFalta(situacao, null, Inicio).Motivo.Should().Be(motivo);
    }

    private static SituacaoDaSessaoNoRegistro Situacao(bool resultadoPublicado = false) =>
        new(resultadoPublicado, PrimeiroDia, HaRegistroVigente: false);

    [Fact]
    public void ToString_DadosDoPedido_NaoTrazASituacao() => _presencas.Falta().ToString().Should().Be(nameof(PresencaPedida));
}
