namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class PresencaDepoisDosLinksTests
{
    private const string Entrevista = "https://salas.example.org/entrevista";
    private const string Discussao = "https://salas.example.org/discussao";
    private readonly PresencasDeTeste _presencas = new(videoconferencia: true);

    [Fact]
    public void Informar_PrimeiroLinkComFalta_MantemAFalta()
    {
        _presencas.Registrar(_presencas.Falta());
        Informar(new(Entrevista, null), new(null, null), Inicio.AddMinutes(1));
        ConferirFalta();
    }

    [Fact]
    public void Informar_TrocaDaEntrevistaComFalta_MantemAFalta()
    {
        Informar(new(Entrevista, Discussao), new(null, null), Agora.AddMinutes(1));
        _presencas.Registrar(_presencas.Falta());
        Informar(new("https://salas.example.org/outra", null), Abertos(), Inicio.AddMinutes(1));
        ConferirFalta();
    }

    [Fact]
    public void Informar_TrocaDaDiscussaoComFalta_MantemAFalta()
    {
        Informar(new(Entrevista, Discussao), new(null, null), Agora.AddMinutes(1));
        _presencas.Registrar(_presencas.Falta());
        Informar(new(null, "https://salas.example.org/outra"), Abertos(), Inicio.AddMinutes(1));
        ConferirFalta();
    }

    [Fact]
    public void Informar_LinkComPresenca_ContinuaExigindoMotivo()
    {
        _presencas.Registrar(_presencas.Presente());
        Informar(new(Entrevista, null), new(null, null), Inicio.AddMinutes(1));
        RegistroDaBancaNaParticipacao registro = Registro();
        registro.ParaRemarcar.Should().Be(SituacaoParaRemarcar.ExigeMotivo);
        _presencas.Sessao.Acoes([], PrimeiroDia, registro.ParaRemarcar, Termino.AddMinutes(1)).AlterarHorario.ExigeMotivoDaRemarcacao.Should().BeTrue();
    }

    [Fact]
    public void Corrigir_DepoisDoLink_PreservaOHistorico()
    {
        PresencaNaSessao anterior = _presencas.Registrar(_presencas.Falta()).Single();
        Informar(new(Entrevista, null), new(null, null), Inicio.AddMinutes(1));
        PresencaNaSessao correcao = _presencas.CorrigirEm(_presencas.Presente(), Inicio.AddMinutes(2));
        (anterior.Numero, anterior.Situacao, correcao.Numero, correcao.Justificativa).Should().Be((1, SituacaoDaPresenca.Falta, 2, PresencasDeTeste.Justificativa));
        _presencas.Vigentes().Should().ContainSingle().Which.Should().BeSameAs(correcao);
    }

    [Fact]
    public void Registrar_AposRemarcacaoELinks_MantemONovoRegistro()
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().Das(Inicio.AddDays(1), Termino.AddDays(1)).Pedida();
        _presencas.Sessao.Alterar(_presencas.Sessao.ConferirAlteracao(pedida, RegrasCompletas, SemRegistro, [], Agora).Value!, null, Autor, []);
        Informar(new(Entrevista, Discussao), new(null, null), Agora.AddMinutes(1));
        PresencaNaSessao registro = _presencas.RegistrarEm(_presencas.Presente(), Inicio.AddDays(1));
        Informar(new(null, "https://salas.example.org/outra"), Abertos(), Inicio.AddDays(1).AddMinutes(1));
        (registro.NumeroDaRemarcacao, _presencas.Sessao.NumeroDaUltimaAlteracao).Should().Be((1, 3));
        _presencas.Vigentes().Should().ContainSingle().Which.Should().BeSameAs(registro);
    }

    private void ConferirFalta()
    {
        RegistroDaBancaNaParticipacao registro = Registro();
        registro.ParaRemarcar.Should().Be(SituacaoParaRemarcar.Impedida);
        _presencas.Sessao.Acoes([], PrimeiroDia, registro.ParaRemarcar, Termino.AddMinutes(1)).AlterarHorario.Permitida.Should().BeFalse();
        _presencas.Sessao.NumeroDaRemarcacao.Should().Be(0);
    }

    private RegistroDaBancaNaParticipacao Registro() =>
        new(_presencas.Participantes[0].Id, _presencas.Vigentes().Single().Situacao, false, false);

    private static LinksAbertos Abertos() => new(LinkDaSala.Ler(Entrevista), LinkDaSala.Ler(Discussao));

    private void Informar(LinksPedidos pedidos, LinksAbertos anteriores, DateTimeOffset instante)
    {
        LinksConferidos conferidos = _presencas.Sessao.ConferirLinks(pedidos, anteriores, instante, false).Value!;
        _presencas.Sessao.InformarLinks(conferidos, Cifrado(conferidos.Entrevista), Cifrado(conferidos.Discussao), Autor, []);
    }

    private static LinkDaSalaCifrado? Cifrado(LinkDaSala? link) => link is null ? null : LinkDaSalaCifrado.Reidratar(link.ParaBytes());
}
