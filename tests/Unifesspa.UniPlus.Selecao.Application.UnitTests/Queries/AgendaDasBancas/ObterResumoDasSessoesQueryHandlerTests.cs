namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

public sealed class ObterResumoDasSessoesQueryHandlerTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact(DisplayName = "Cada chamada sai uma vez, em ordem de número, com a forma e o primeiro dia dela")]
    public async Task Handle_DuasChamadas_SaemEmOrdemDeNumero()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        Guid segunda = Guid.CreateVersion7();
        cenario.Agenda.PublicarChamada(segunda);
        Encaminhar(cenario, Origem(cenario, segunda, 2, "AC"), Origem(cenario, cenario.Agenda.Banca.ChamadaId, 1, "AC"),
            Origem(cenario, cenario.Agenda.Banca.ChamadaId, 1, "LB_PPI"));

        ResumoDasSessoesDto resumo = await cenario.ResumirAsync();

        CodigoComRotulo<FormaDaSessao> presencial = CodigoComRotulo<FormaDaSessao>.De(FormaDaSessao.Presencial);
        resumo.Chamadas.Select(static lida => (lida.Id, lida.Numero, lida.FormaDaSessao, lida.PrimeiroDiaPermitido)).Should().Equal(
            (cenario.Agenda.Banca.ChamadaId, 1, presencial, new(2027, 2, 3)), (segunda, 2, presencial, new(2027, 2, 3)));
        await cenario.Cadastros.Received(1).ListarOrigensAsync(new CadastrosVisiveis(cenario.Agenda.Banca.BancaId), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Os motivos da falta são só os desfavoráveis do edital da chamada, em ordem de código, para quem quer que abra o resumo")]
    public async Task Handle_MotivosDaFalta_SaoOsDesfavoraveisDoEdital()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        Encaminhar(cenario, Origem(cenario, cenario.Agenda.Banca.ChamadaId, 1, "AC"));

        (await cenario.ResumirAsync()).Chamadas.Single().MotivosDaFalta.Should().Equal(cenario.Presencas.DoEdital.Take(2)
            .Select(motivo => new MotivoDaFaltaDto(motivo.MotivoDeDecisaoOrigemId, motivo.Codigo.Valor, motivo.Descricao)));
    }

    [Fact]
    public async Task Handle_EditalSemMotivo_TrazAListaVazia()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        cenario.Presencas.Motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs([]);
        Encaminhar(cenario, Origem(cenario, cenario.Agenda.Banca.ChamadaId, 1, "AC"));

        JsonSerializer.Serialize(await cenario.ResumirAsync(), Json).Should().Contain("\"motivosDaFalta\":[]");
    }

    [Fact]
    public async Task Handle_BancaSemFormaDeclaradaNaChamada_OmiteAForma()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar, forma: null);
        Encaminhar(cenario, Origem(cenario, cenario.Agenda.Banca.ChamadaId, 1, "AC"));

        string json = JsonSerializer.Serialize(await cenario.ResumirAsync(), Json);

        json.Should().NotContain("formaDaSessao").And.Contain("\"primeiroDiaPermitido\":\"2027-02-03\"");
    }

    [Fact]
    public async Task Handle_NenhumaConvocacaoRecebida_DevolveListaVazia()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        Encaminhar(cenario);

        (await cenario.ResumirAsync()).Chamadas.Should().BeEmpty();
    }

    private static OrigemDosCadastros Origem(CenarioDasConsultasDaAgenda cenario, Guid chamadaId, int numero, string modalidade) =>
        new(chamadaId, NumeroDaChamada.Criar(numero).Value!, cenario.Agenda.VersaoDaChamada.Id, modalidade);

    private static void Encaminhar(CenarioDasConsultasDaAgenda cenario, params OrigemDosCadastros[] origens) =>
        cenario.Cadastros.ListarOrigensAsync(default!, default).ReturnsForAnyArgs(origens);
}
