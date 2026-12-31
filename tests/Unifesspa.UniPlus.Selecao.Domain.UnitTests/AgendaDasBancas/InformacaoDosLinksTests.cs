namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class InformacaoDosLinksTests
{
    private const string Entrevista = "https://salas.example.org/entrevista";
    private const string Discussao = "https://salas.example.org/discussao";
    private const string OutraEntrevista = "https://salas.example.org/outra";
    private const string Meet = "https://meet.google.com/abc-defg-hij";
    private const string Webex = "https://exemplo.webex.com/exemplo/j.php";
    private static readonly LinksAbertos SemLinks = new(null, null);

    [Fact]
    public void RecusasParaInformarLinks_Videoconferencia_AceitaOsDois() =>
        new SessaoAgendadaBuilder().Build().RecusasParaInformarLinks(false).Should().Be(new RecusasDosLinks(null, null));

    [Fact]
    public void RecusasParaInformarLinks_Presencial_RecusaOsDois()
    {
        RecusasDosLinks recusas = new SessaoAgendadaBuilder().Presencial().Build().RecusasParaInformarLinks(false);

        recusas.Should().Be(new RecusasDosLinks(SessaoDaBancaErrors.LinkNaSessaoPresencial(), SessaoDaBancaErrors.LinkNaSessaoPresencial()));
        recusas.Entrevista!.Code.Should().Be(SessaoDaBancaErrorCodes.AcessoInvalido);
    }

    [Fact(DisplayName = "Na presencial, são conferidos a forma da sessão e o formato de cada link")]
    public void ConferirLinks_Presencial_RecusaCadaCampoEnviado()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();

        Result<LinksConferidos> resultado = sessao.ConferirLinks(new("sem-endereco", Discussao), SemLinks, Agora, false);

        Recusas(resultado).Should().Equal(
            ("linkDaEntrevista", SessaoDaBancaErrorCodes.AcessoInvalido, SessaoDaBancaErrors.LinkNaSessaoPresencial().Message),
            ("linkDaDiscussao", SessaoDaBancaErrorCodes.AcessoInvalido, SessaoDaBancaErrors.LinkNaSessaoPresencial().Message),
            ("linkDaEntrevista", SessaoDaBancaErrorCodes.AcessoInvalido, SessaoDaBancaErrors.LinkInvalido().Message));
    }

    [Fact]
    public void ConferirLinks_DoisLinksInvalidos_DevolveAsDuasRecusas()
    {
        Result<LinksConferidos> resultado = new SessaoAgendadaBuilder().Build()
            .ConferirLinks(new("http://salas.example.org/a", "https://pessoa:senha@salas.example.org/b"), SemLinks, Agora, false);

        Recusas(resultado).Should().Equal(
            ("linkDaEntrevista", SessaoDaBancaErrorCodes.AcessoInvalido, SessaoDaBancaErrors.LinkInvalido().Message),
            ("linkDaDiscussao", SessaoDaBancaErrorCodes.AcessoInvalido, SessaoDaBancaErrors.LinkInvalido().Message));
    }

    [Theory(DisplayName = "Com um link recusado, o outro não é aceito sozinho nem comparado com ele")]
    [InlineData("", Discussao, "linkDaEntrevista")]
    [InlineData(Discussao, "texto", "linkDaDiscussao")]
    public void ConferirLinks_UmLinkInvalido_RecusaSoEle(string entrevista, string discussao, string campo) =>
        Recusas(new SessaoAgendadaBuilder().Build().ConferirLinks(new(entrevista, discussao), SemLinks, Agora, false))
            .Select(recusa => recusa.Campo).Should().Equal(campo);

    [Theory(DisplayName = "No Google Meet a sala é o caminho: parâmetros, maiúsculas, âncora e barra no fim não fazem outra")]
    [InlineData(Meet + "?authuser=1", Meet + "?authuser=2")]
    [InlineData(Meet, Meet + "?authuser=0")]
    [InlineData(Meet, "https://MEET.google.com/ABC-DEFG-HIJ/")]
    [InlineData(Meet, Meet + "#sala")]
    public void ConferirLinks_MesmaSalaDoMeet_Recusa(string entrevista, string discussao) =>
        ConferirMesmaSala(entrevista, discussao);

    [Theory(DisplayName = "Em outro servidor, o mesmo endereço, sem contar a âncora e a barra no fim, é a mesma sala")]
    [InlineData(Entrevista, Entrevista)]
    [InlineData(Entrevista, Entrevista + "#sala")]
    [InlineData(Entrevista, Entrevista + "/")]
    [InlineData(Entrevista + "?sala=1", "https://SALAS.example.org:443/entrevista/?sala=1")]
    [InlineData(Webex + "?MTID=m1", Webex + "?MTID=m1")]
    public void ConferirLinks_MesmoEnderecoForaDoMeet_Recusa(string entrevista, string discussao) =>
        ConferirMesmaSala(entrevista, discussao);

    [Theory(DisplayName = "Servidor, porta, caminho ou parâmetros diferentes, fora do Meet, fazem outra sala")]
    [InlineData(Webex + "?MTID=m1", Webex + "?MTID=m2")]
    [InlineData(Entrevista, Entrevista + "?senha=1")]
    [InlineData(Entrevista, "https://salas.example.org/Entrevista")]
    [InlineData(Entrevista, "https://salas.example.org:8443/entrevista")]
    [InlineData(Entrevista, "https://outra.example.org/entrevista")]
    [InlineData(Meet, "https://meet.google.com/xyz-defg-hij")]
    [InlineData(Meet, "https://salas.example.org/abc-defg-hij")]
    public void ConferirLinks_SalasDiferentes_Aceita(string entrevista, string discussao) =>
        new SessaoAgendadaBuilder().Build().ConferirLinks(new(entrevista, discussao), SemLinks, Agora, false).IsSuccess.Should().BeTrue();

    [Theory(DisplayName = "A sala também é comparada com o link que já está gravado")]
    [InlineData(null, Entrevista + "#sala", Entrevista, null)]
    [InlineData(Discussao, null, null, Discussao)]
    [InlineData(null, Meet + "?authuser=2", Meet + "?authuser=1", null)]
    public void ConferirLinks_MesmaSalaDoLinkGravado_Recusa(
        string? entrevista, string? discussao, string? entrevistaGravada, string? discussaoGravada)
    {
        Result<LinksConferidos> resultado = new SessaoAgendadaBuilder().Build()
            .ConferirLinks(new(entrevista, discussao), Abertos(entrevistaGravada, discussaoGravada), Agora, false);

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.LinksDaMesmaSala);
    }

    [Fact(DisplayName = "Para saber se algo mudou vale o link inteiro: outro parâmetro é outro link, mesmo na mesma sala do Meet")]
    public void ConferirLinks_OutroParametroNoLinkGravado_Muda()
    {
        Result<LinksConferidos> resultado = new SessaoAgendadaBuilder().Build()
            .ConferirLinks(new(Meet + "?authuser=2", null), Abertos(Meet + "?authuser=1", null), Agora, false);

        resultado.Value!.Entrevista!.ParaTexto().Should().Be(Meet + "?authuser=2");
    }

    [Theory(DisplayName = "Sem link enviado, ou só com os que já estão gravados, nada muda")]
    [InlineData(null, null)]
    [InlineData("  " + Entrevista + "  ", null)]
    [InlineData(Entrevista, Discussao)]
    public void ConferirLinks_NadaMuda_Recusa(string? entrevista, string? discussao)
    {
        Result<LinksConferidos> resultado = new SessaoAgendadaBuilder().Build()
            .ConferirLinks(new(entrevista, discussao), Abertos(Entrevista, Discussao), Agora, false);

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.SemAlteracao);
    }

    [Fact]
    public void InformarLinks_PrimeirosLinks_GravaESemMudarOAviso()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();

        AlteracaoDaSessao alteracao = Informar(sessao, new(Entrevista, Discussao), SemLinks);

        (sessao.VersaoDaSessao, sessao.NumeroDoAviso, sessao.NumeroDaUltimaAlteracao).Should().Be((2, 1, 1));
        (alteracao.Numero, alteracao.LinkDaEntrevistaAnterior, alteracao.LinkDaDiscussaoAnterior).Should().Be((1, null, null));
        (alteracao.AlteradaPorEmissor, alteracao.AlteradaPorContaId, alteracao.AlteradaEm).Should().Be((Autor.Emissor, Autor.ContaId, Agora));
        sessao.LinkDaEntrevista!.ParaBytes().Should().Equal(LinkDaSala.Ler(Entrevista)!.ParaBytes());
        sessao.LinkDaDiscussao!.ParaBytes().Should().Equal(LinkDaSala.Ler(Discussao)!.ParaBytes());
    }

    [Fact(DisplayName = "Trocar o link da entrevista aumenta o número do aviso e guarda o anterior")]
    public void InformarLinks_TrocaDaEntrevista_AumentaOAviso()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        Informar(sessao, new(Entrevista, Discussao), SemLinks);
        (LinkDaSalaCifrado? entrevista, LinkDaSalaCifrado? discussao) = (sessao.LinkDaEntrevista, sessao.LinkDaDiscussao);

        AlteracaoDaSessao alteracao = Informar(sessao, new(OutraEntrevista, null), Abertos(Entrevista, Discussao));

        (sessao.VersaoDaSessao, sessao.NumeroDoAviso, sessao.NumeroDaUltimaAlteracao).Should().Be((3, 2, 2));
        (alteracao.LinkDaEntrevistaAnterior, alteracao.LinkDaDiscussaoAnterior).Should().Be((entrevista, discussao));
        sessao.LinkDaDiscussao.Should().BeSameAs(discussao);
    }

    [Theory(DisplayName = "O link da discussão, novo ou trocado, não muda o aviso nem o link da entrevista")]
    [InlineData(null)]
    [InlineData("https://salas.example.org/anterior")]
    public void InformarLinks_SoADiscussao_MantemAEntrevistaEOAviso(string? discussaoAnterior)
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        Informar(sessao, new(Entrevista, discussaoAnterior), SemLinks);
        LinkDaSalaCifrado? entrevista = sessao.LinkDaEntrevista;

        Informar(sessao, new(null, Discussao), Abertos(Entrevista, discussaoAnterior));

        sessao.LinkDaEntrevista.Should().BeSameAs(entrevista);
        sessao.NumeroDoAviso.Should().Be(1);
    }

    [Fact]
    public void InformarLinks_AMesmaConferenciaDuasVezes_LancaPorErroDeProgramacao()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        LinksConferidos conferidos = sessao.ConferirLinks(new(Entrevista, null), SemLinks, Agora, false).Value!;
        sessao.InformarLinks(conferidos, Cifrado(conferidos.Entrevista), null, Autor, []);

        FluentActions.Invoking(() => sessao.InformarLinks(conferidos, null, null, Autor, [])).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ToString_LinksDoPedidoEAbertos_NaoOsImprimem() =>
        $"{new LinksPedidos(Entrevista, Discussao)}{Abertos(Entrevista, Discussao)}".Should().NotContain("salas.example.org");

    private static void ConferirMesmaSala(string entrevista, string discussao) =>
        Recusas(new SessaoAgendadaBuilder().Build().ConferirLinks(new(entrevista, discussao), SemLinks, Agora, false))
            .Select(recusa => (recusa.Campo, recusa.Codigo)).Should().Equal((null, SessaoDaBancaErrorCodes.LinksDaMesmaSala));

    private static (string? Campo, string Codigo, string Mensagem)[] Recusas(Result<LinksConferidos> resultado) =>
        [.. resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code, recusa.Error.Message))];

    private static LinksAbertos Abertos(string? entrevista, string? discussao) => new(LinkDaSala.Ler(entrevista), LinkDaSala.Ler(discussao));

    private static AlteracaoDaSessao Informar(SessaoAgendada sessao, LinksPedidos pedidos, LinksAbertos gravados)
    {
        LinksConferidos conferidos = sessao.ConferirLinks(pedidos, gravados, Agora, false).Value!;
        return sessao.InformarLinks(conferidos, Cifrado(conferidos.Entrevista), Cifrado(conferidos.Discussao), Autor, []);
    }

    private static LinkDaSalaCifrado? Cifrado(LinkDaSala? link) => link is null ? null : LinkDaSalaCifrado.Reidratar(link.ParaBytes());
}
