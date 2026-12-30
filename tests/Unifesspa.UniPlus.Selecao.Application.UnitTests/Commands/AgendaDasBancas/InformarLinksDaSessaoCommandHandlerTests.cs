namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

public sealed class InformarLinksDaSessaoCommandHandlerTests
{
    private const string Invalido = "http://salas.example.org/sem-protecao";

    [Fact]
    public async Task Handle_TrocaDaEntrevista_DevolveAvisoDaParticipacaoVigente()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, null);
        Guid participacao = (await cenario.Agenda.ListarParticipacoesVigentesAsync(sessao.Id, CancellationToken.None)).Single();

        (await cenario.InformarLinksAsync(sessao, LinkDaEntrevista + "?sala=2", null)).IsSuccess.Should().BeTrue();

        SessaoDoParticipanteDefinidaEvent aviso = cenario.Mensagens.Cast<SessaoDoParticipanteDefinidaEvent>().Should().ContainSingle().Which;
        (aviso.ParticipacaoId, aviso.NumeroDoAviso).Should().Be((participacao, 2));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_PrimeiraEntrevistaOuDiscussao_NaoDevolveAviso(bool primeiraEntrevista)
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = primeiraEntrevista ? cenario.NovaSessao(Videoconferencia).Sessao : cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, null);

        (await cenario.InformarLinksAsync(sessao, primeiraEntrevista ? LinkDaEntrevista : null, primeiraEntrevista ? null : LinkDaDiscussao)).IsSuccess.Should().BeTrue();

        cenario.Mensagens.Should().BeEmpty();
        await cenario.Agenda.DidNotReceive().ListarParticipacoesVigentesAsync(sessao.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Recusa_NaoDevolveAviso()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;

        (await cenario.InformarLinksAsync(sessao, Invalido, null)).IsFailure.Should().BeTrue();

        cenario.Mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DisputaNaTrocaDaEntrevista_NaoDevolveAviso()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, null);
        cenario.FalharAoGravar(new DbUpdateConcurrencyException());

        (await cenario.InformarLinksAsync(sessao, LinkDaEntrevista + "?sala=2", null)).IsFailure.Should().BeTrue();

        cenario.Mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DoisLinks_CifraGravaEDevolveAVersao()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        AlteracaoDaSessao? alteracao = null;
        cenario.Agenda.Adicionar(Arg.Do<AlteracaoDaSessao>(gravada => alteracao = gravada));

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.InformarLinksAsync(sessao, LinkDaEntrevista, LinkDaDiscussao);

        resultado.Value.Should().Be(new SessaoDaBancaGravadaDto(sessao.Id, 2));
        sessao.LinkDaEntrevista!.ParaBytes().Should().Equal(Cifrar(LinkDaEntrevista).ParaBytes());
        sessao.LinkDaDiscussao!.ParaBytes().Should().Equal(Cifrar(LinkDaDiscussao).ParaBytes());
        (alteracao!.AlteradaPorContaId, alteracao.AlteradaEm).Should().Be((Presidencia.ContaId, Instante));
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SoADiscussao_MantemAEntrevistaECifraSoOQueMuda()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, null);
        LinkDaSalaCifrado? entrevista = sessao.LinkDaEntrevista;

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.InformarLinksAsync(sessao, null, LinkDaDiscussao);

        resultado.IsSuccess.Should().BeTrue();
        sessao.LinkDaEntrevista.Should().BeSameAs(entrevista);
        await cenario.Cifrador.ReceivedWithAnyArgs(1).CifrarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_SessaoComLinks_RegistraASessaoUmaVezAntesDeDecifrar()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, LinkDaDiscussao);
        List<string> ordem = [];
        cenario.Verificador.WhenForAnyArgs(v => v.RegistrarParaCadaAsync(default!, default!, default!, default, default)).Do(_ => ordem.Add("registro"));
        cenario.Cifrador.WhenForAnyArgs(c => c.DecifrarAsync(default!, default)).Do(_ => ordem.Add("decifrar"));

        (await cenario.InformarLinksAsync(sessao, LinkDaEntrevista + "?sala=2", null)).IsSuccess.Should().BeTrue();

        ordem.Should().Equal("registro", "decifrar", "decifrar");
        await ConferirRegistroDaSessaoAsync(cenario, sessao);
    }

    [Fact]
    public async Task Handle_SessaoSemLink_NaoRegistraAlemDaRota()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;

        await cenario.InformarLinksAsync(sessao, LinkDaEntrevista, null);

        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_RegistroDeAcessoFalho_NaoDecifraNemGrava()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, null);
        cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException());

        await cenario.Invoking(alvo => alvo.InformarLinksAsync(sessao, null, LinkDaDiscussao))
            .Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
        await cenario.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
        await cenario.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Não há limite de horário: a sessão em andamento também recebe o link")]
    public async Task Handle_SessaoEmAndamento_Grava()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.PassarOTempoAte(Inicio);

        (await cenario.InformarLinksAsync(sessao, LinkDaEntrevista, null)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Designação, versão vigente, existência da sessão e versão lida recusam antes de abrir ou conferir link")]
    public async Task Handle_AcessoSessaoEPrecondicao_RecusaUmaDeCadaVezNaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, LinkDaDiscussao);

        await ConferirRecusaUnicaAsync(cenario, sessao, SessaoDaBancaErrorCodes.PrecondicaoFalhou);
        cenario.Agenda.ObterNaBancaAsync(sessao.Id, cenario.Banca.BancaId, Arg.Any<CancellationToken>()).Returns((SessaoAgendada?)null);
        await ConferirRecusaUnicaAsync(cenario, sessao, SessaoDaBancaErrorCodes.NaoEncontrada);
        cenario.EntrarEmVigorOutraVersao();
        await ConferirRecusaUnicaAsync(cenario, sessao, AtoDaBancaErrorCodes.ConfiguracaoMudou);
        cenario.Perder(PermissaoSelecao.SessoesDaBancaConduzir);
        await ConferirRecusaUnicaAsync(cenario, sessao, AtoDaBancaErrorCodes.DesignacaoMudou);

        await cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_DoisLinksInvalidos_DuasRecusasSemCifrarNemRepetirOsLinks()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.InformarLinksAsync(sessao, Invalido, Invalido);

        await ConferirSemGravarAsync(cenario, resultado,
            ("linkDaEntrevista", SessaoDaBancaErrorCodes.AcessoInvalido), ("linkDaDiscussao", SessaoDaBancaErrorCodes.AcessoInvalido));
        string.Join(' ', resultado.Errors.Select(static recusa => recusa.ToString())).Should().NotContain("salas.example.org");
        await cenario.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    [Theory(DisplayName = "Mesma sala, contando o que está gravado, ou nada a mudar: recusa sem cifrar, e o registro do acesso à sessão fica")]
    [InlineData(null, LinkDaEntrevista, SessaoDaBancaErrorCodes.LinksDaMesmaSala)]
    [InlineData(LinkDaEntrevista, null, SessaoDaBancaErrorCodes.SemAlteracao)]
    [InlineData(null, null, SessaoDaBancaErrorCodes.SemAlteracao)]
    public async Task Handle_MesmaSalaOuSemMudanca_Recusa(string? entrevista, string? discussao, string codigo)
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessaoComLinksInformados(LinkDaEntrevista, null);

        await ConferirSemGravarAsync(cenario, await cenario.InformarLinksAsync(sessao, entrevista, discussao), (null, codigo));

        await cenario.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
        await ConferirRegistroDaSessaoAsync(cenario, sessao);
    }

    [Fact]
    public async Task Handle_OutraPessoaGravaAntes_DescartaERecusaAPrecondicao()
    {
        CenarioDaAgendaDeTeste cenario = NovoCenario();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.FalharAoGravar(new DbUpdateConcurrencyException());

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.InformarLinksAsync(sessao, LinkDaEntrevista, null);

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.PrecondicaoFalhou);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public void ToString_Comando_NaoImprimeOsLinks()
    {
        InformarLinksDaSessaoCommand comando = new(
            new(Guid.Empty, null!, Guid.Empty, PrecondicaoIfMatch.Ausente), new(LinkDaEntrevista, LinkDaDiscussao));

        comando.ToString().Should().Be(nameof(InformarLinksDaSessaoCommand));
    }

    // Com a versão lida antiga e os dois links inválidos, a recusa do acesso ou da sessão é a única.
    private static async Task ConferirRecusaUnicaAsync(CenarioDaAgendaDeTeste cenario, SessaoAgendada sessao, string codigo)
    {
        PrecondicaoIfMatch antiga = PrecondicaoIfMatch.DeTags(["\"9\""]);
        await ConferirSemGravarAsync(cenario, await cenario.InformarLinksAsync(sessao, Invalido, Invalido, antiga), (null, codigo));
    }

    private static Task ConferirRegistroDaSessaoAsync(CenarioDaAgendaDeTeste cenario, SessaoAgendada sessao) =>
        cenario.Verificador.Received(1).RegistrarParaCadaAsync(cenario.Acesso.Decisao, ResourceTiposSelecao.SessaoDaBanca,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == sessao.Id), false, Arg.Any<CancellationToken>());

    private static CenarioDaAgendaDeTeste NovoCenario()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        cenario.EntrarPor(PermissaoSelecao.SessoesDaBancaConduzir);
        return cenario;
    }
}
