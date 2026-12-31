namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

public sealed class TentarSalasDeNovoNaListaTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(true, true, true, true, true)]
    [InlineData(false, true, true, true, false)]
    [InlineData(true, false, true, true, false)]
    [InlineData(true, true, false, true, false)]
    [InlineData(true, true, true, false, false)]
    public async Task Listar_ConformePermissaoIntegracaoFormaESituacao_MostraAcao(
        bool conduz, bool ligada, bool video, bool pendente, bool esperada)
    {
        CenarioDasConsultasDaAgenda cenario = new(
            conduz ? PermissaoSelecao.SessoesDaBancaConduzir : PermissaoSelecao.SessoesDaBancaAgendar,
            video ? "VIDEOCONFERENCIA" : "PRESENCIAL");
        cenario.Integracao.Ligada.Returns(ligada);
        MostrarSessao(cenario, video, pendente);
        SessaoAgendadaDto dto = (await cenario.ListarAsync()).Itens.Single();
        dto.Acoes!.TentarSalasDeNovo.Should().Be(esperada ? new AcaoDaSessaoDto(true, null) : null);
        string json = JsonSerializer.Serialize(dto, Json);
        json.Contains("tentarSalasDeNovo", StringComparison.Ordinal).Should().Be(esperada);
        if (conduz && video) dto.Acoes.InformarLinkDaEntrevista.Should().NotBeNull();
    }

    private static void MostrarSessao(CenarioDasConsultasDaAgenda cenario, bool video, bool pendente)
    {
        SessaoNaAgenda item = cenario.Sessao(video ? Videoconferencia : Presencial);
        if (video) item.Sessao.AtualizarSalas(true);
        if (video && pendente) item.Sessao.Salas!.Entrevista.FalhaDefinitiva(DateTimeOffset.UnixEpoch);
        cenario.Mostrar(item);
    }

    [Fact]
    public async Task Listar_SemSalas_OmiteAcao()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConduzir, "VIDEOCONFERENCIA");
        cenario.Integracao.Ligada.Returns(true);
        cenario.Mostrar(cenario.Sessao(Videoconferencia));
        (await cenario.ListarAsync()).Itens.Single().Acoes!.TentarSalasDeNovo.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Listar_ConvitesNaoEnviadosOuIncompletos_MostraAcao(bool incompletos)
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConduzir, "VIDEOCONFERENCIA");
        cenario.Integracao.Ligada.Returns(true);
        SessaoNaAgenda item = cenario.Sessao(Videoconferencia);
        item.Sessao.AtualizarSalas(true);
        SalaDaSessao sala = item.Sessao.Salas!.Entrevista;
        sala.ReservarEvento("evento");
        sala.EventoCriado();
        sala.ConferenciaDisponivel("sala");
        sala.RegistrarConfiguracao(true, true);
        if (incompletos) sala.RegistrarConvites(true);
        else sala.FalhaDefinitiva(DateTimeOffset.UnixEpoch);
        cenario.Mostrar(item);
        (await cenario.ListarAsync()).Itens.Single().Acoes!.TentarSalasDeNovo.Should().Be(new AcaoDaSessaoDto(true, null));
    }
}
