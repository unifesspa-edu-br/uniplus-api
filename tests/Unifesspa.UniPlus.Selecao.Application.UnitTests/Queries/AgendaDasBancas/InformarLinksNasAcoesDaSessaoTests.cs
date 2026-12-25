namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

/// <summary>O que a consulta das sessões diz sobre informar os links à mão.</summary>
public sealed class InformarLinksNasAcoesDaSessaoTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Theory(DisplayName = "A consulta e a gravação concordam sobre informar os links em cada forma de sessão")]
    [InlineData("VIDEOCONFERENCIA", true)]
    [InlineData("PRESENCIAL", false)]
    public async Task Handle_ComoConducao_ConcordaComAGravacao(string forma, bool aceita)
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConduzir, forma);
        SessaoNaAgenda item = cenario.Sessao(aceita ? Videoconferencia : Presencial, ("2027000001", true));
        cenario.Mostrar(item);
        cenario.Agenda.EntrarPor(PermissaoSelecao.SessoesDaBancaConduzir);

        AcoesDaSessaoDto acoes = (await cenario.ListarAsync()).Itens.Single().Acoes!;
        bool gravou = (await cenario.Agenda.InformarLinksAsync(item.Sessao, LinkDaEntrevista, LinkDaDiscussao)).IsSuccess;

        gravou.Should().Be(aceita);
        (acoes.InformarLinkDaEntrevista?.Permitida ?? false).Should().Be(aceita);
        (acoes.InformarLinkDaDiscussao?.Permitida ?? false).Should().Be(aceita);
    }

    [Fact]
    public async Task Handle_VideoconferenciaComoConducao_PermiteOsDoisSemMotivo()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConduzir, "VIDEOCONFERENCIA");
        cenario.Mostrar(cenario.Sessao(Videoconferencia, ("2027000001", true)));

        AcoesDaSessaoDto acoes = (await cenario.ListarAsync()).Itens.Single().Acoes!;

        acoes.InformarLinkDaEntrevista.Should().Be(new AcaoDaSessaoDto(true, null));
        acoes.InformarLinkDaDiscussao.Should().Be(new AcaoDaSessaoDto(true, null));
    }

    [Theory(DisplayName = "Quem só agenda pela unidade, e a sessão presencial, não recebem as ações dos links")]
    [InlineData("VIDEOCONFERENCIA", false)]
    [InlineData("PRESENCIAL", true)]
    public async Task Handle_SemLinkAInformar_OmiteAsAcoesDosLinks(string forma, bool conduz)
    {
        CenarioDasConsultasDaAgenda cenario = new(
            conduz ? PermissaoSelecao.SessoesDaBancaConduzir : PermissaoSelecao.SessoesDaBancaAgendar, forma);
        cenario.Mostrar(cenario.Sessao(forma == "PRESENCIAL" ? Presencial : Videoconferencia, ("2027000001", true)));

        string json = JsonSerializer.Serialize((await cenario.ListarAsync()).Itens.Single(), Json);

        json.Should().Contain("\"alterarDados\"").And.NotContain("informarLink");
    }
}
