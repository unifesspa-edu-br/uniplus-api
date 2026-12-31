namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LinksDasSalasTests
{
    [Fact]
    public void RegistrarLinksDasSalas_SemSalas_NaoGrava()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.RegistrarLinksDasSalas(Link(1), Link(2));
        sessao.LinkDaEntrevista.Should().BeNull();
        sessao.LinkDaDiscussao.Should().BeNull();
    }

    [Fact]
    public void RegistrarLinksDasSalas_AntesDePronta_NaoGrava()
    {
        SessaoAgendada sessao = Criar();
        Preparar(sessao.Salas!.Entrevista);
        sessao.RegistrarLinksDasSalas(Link(1), Link(2));
        sessao.LinkDaEntrevista.Should().BeNull();
        sessao.LinkDaDiscussao.Should().BeNull();
    }

    [Fact]
    public void RegistrarLinksDasSalas_Prontas_GravaUmaVezEPreservaNaReconfiguracao()
    {
        SessaoAgendada sessao = Criar();
        Preparar(sessao.Salas!.Entrevista);
        Preparar(sessao.Salas.Discussao);
        sessao.Salas.Entrevista.RegistrarConfiguracao(true, true);
        sessao.Salas.Discussao.RegistrarConfiguracao(true, true);
        LinkDaSalaCifrado entrevista = Link(1), discussao = Link(2);
        sessao.RegistrarLinksDasSalas(entrevista, discussao);
        sessao.RegistrarLinksDasSalas(Link(3), Link(4));
        sessao.Salas.Reconfigurar();
        sessao.RegistrarLinksDasSalas(null, null);
        sessao.LinkDaEntrevista.Should().BeSameAs(entrevista);
        sessao.LinkDaDiscussao.Should().BeSameAs(discussao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RegistrarLinksDasSalas_Cancelamento_ApagaLinks(bool confirmado)
    {
        SessaoAgendada sessao = ComLinks();
        sessao.Salas!.Cancelar();
        if (confirmado) { sessao.Salas.Entrevista.CancelamentoConfirmado(); sessao.Salas.Discussao.CancelamentoConfirmado(); }
        sessao.RegistrarLinksDasSalas(null, null);
        sessao.LinkDaEntrevista.Should().BeNull();
        sessao.LinkDaDiscussao.Should().BeNull();
    }

    [Fact]
    public void RegistrarLinksDasSalas_EventoAusente_ApagaLinkDaSalaPerdida()
    {
        SessaoAgendada sessao = ComLinks();
        sessao.Salas!.Entrevista.Reconfigurar();
        sessao.Salas.Entrevista.EventoAusente();
        sessao.RegistrarLinksDasSalas(null, null);
        sessao.LinkDaEntrevista.Should().BeNull();
        sessao.LinkDaDiscussao.Should().NotBeNull();
    }

    [Fact]
    public void RegistrarLinksDasSalas_LinkInformado_PreservaLink()
    {
        SessaoAgendada sessao = ComLinks();
        LinkDaSalaCifrado anterior = sessao.LinkDaEntrevista!;
        sessao.Salas!.Entrevista.InformarLink();
        sessao.RegistrarLinksDasSalas(Link(3), null);
        sessao.LinkDaEntrevista.Should().BeSameAs(anterior);
    }

    [Fact]
    public void AtualizarSalas_SemPessoas_ApagaLinksAutomaticos()
    {
        SessaoAgendada sessao = ComLinks();
        sessao.AtualizarSalas(false);
        sessao.LinkDaEntrevista.Should().BeNull();
        sessao.LinkDaDiscussao.Should().BeNull();
    }

    [Fact]
    public void AtualizarSalas_SemPessoas_PreservaLinkInformado()
    {
        SessaoAgendada sessao = ComLinks();
        LinkDaSalaCifrado manual = Link(3);
        LinksConferidos conferidos = sessao.ConferirLinks(new("https://salas.example.org/manual", null), new(null, null),
            SessaoAgendadaBuilder.Agora, false).Value!;
        sessao.InformarLinks(conferidos, manual, null, SessaoAgendadaBuilder.Autor, []);
        sessao.AtualizarSalas(false);
        sessao.LinkDaEntrevista.Should().BeSameAs(manual);
        sessao.LinkDaDiscussao.Should().BeNull();
    }

    private static SessaoAgendada Criar()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.AtualizarSalas(true);
        return sessao;
    }

    private static SessaoAgendada ComLinks()
    {
        SessaoAgendada sessao = Criar();
        Preparar(sessao.Salas!.Entrevista);
        Preparar(sessao.Salas.Discussao);
        sessao.Salas.Entrevista.RegistrarConfiguracao(true, true);
        sessao.Salas.Discussao.RegistrarConfiguracao(true, true);
        sessao.RegistrarLinksDasSalas(Link(1), Link(2));
        return sessao;
    }

    private static void Preparar(SalaDaSessao sala)
    {
        sala.ReservarEvento("evento");
        sala.EventoCriado();
        sala.ConferenciaDisponivel("sala");
    }

    private static LinkDaSalaCifrado Link(byte valor) => LinkDaSalaCifrado.Reidratar([valor]);
}
