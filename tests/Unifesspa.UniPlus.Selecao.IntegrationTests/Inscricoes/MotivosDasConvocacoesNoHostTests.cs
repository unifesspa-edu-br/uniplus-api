namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static EntrevistaNaConvocacaoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MotivosDasConvocacoesNoHostTests(CascadingFixture fixture) : IAsyncLifetime
{
    public async Task InitializeAsync() => await ConsumidorDoEncaminhamento(fixture).StopAndDrainAsync();

    public async Task DisposeAsync() => await ConsumidorDoEncaminhamento(fixture).StartAsync();

    [Theory]
    [InlineData(false, "SEM_DURACAO_NA_ANALISE")]
    [InlineData(true, "SEM_HORARIO_LIVRE")]
    public async Task Consultar_EntrevistaSemDuracaoOuHorario_InformaMotivo(bool comDuracao, string esperado)
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        if (comDuracao) await DefinirDuracaoAsync(candidata, bancas.Bancas[0]);
        Guid convocacao = await EnviarAsync(candidata, bancas);
        JsonElement item = await ConsultarAsync(candidata, bancas, convocacao);
        Codigos(item, "motivosDaEsperaPorEntrevista").Should().Contain(esperado);
    }

    [Fact]
    public async Task Consultar_EntrevistaMarcada_NaoInformaMotivos()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        Guid convocacao = await EnviarAsync(candidata, bancas);
        (await bancas.AguardarEncaminhamentosAsync(convocacao)).Should().ContainSingle();
        JsonElement item = await ConsultarAsync(candidata, bancas, convocacao);
        Codigos(item, "motivosDaEsperaPorEntrevista").Should().BeEmpty();
        Codigos(item, "motivosParaRemarcarEntrevista").Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_DesignacaoRevogadaAntesDaSessao_InformaBancaIncompleta()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        Guid convocacao = await EnviarAsync(candidata, bancas);
        (await bancas.AguardarEncaminhamentosAsync(convocacao)).Should().ContainSingle();
        await RevogarDesignacaoAsync(candidata, bancas.Bancas[0]);
        JsonElement item = await ConsultarAsync(candidata, bancas, convocacao);
        Codigos(item, "motivosParaRemarcarEntrevista").Should().Contain("BANCA_INCOMPLETA");
    }

    private static async Task<Guid> EnviarAsync(CandidataInscritaDeTeste candidata, ConvocadosParaAsBancasDeTeste bancas)
    {
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await EncaminharDeNovoAsync(candidata, convocacao);
        return convocacao;
    }

    private async Task<JsonElement> ConsultarAsync(
        CandidataInscritaDeTeste candidata, ConvocadosParaAsBancasDeTeste bancas, Guid convocacao)
    {
        PedidosDaIndicacaoDeTeste pedidos = new(fixture);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, pedidos.Conta,
            UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.BancasIndicar.Codigo);
        string chamada = await bancas.RotaDaChamadaAsync(convocacao);
        string fase = ConvocadosParaAsBancasDeTeste.RotaDaFase(chamada);
        using HttpClient cliente = candidata.Host.CreateClient();
        using HttpResponseMessage resposta = await pedidos.EnviarPorAsync(cliente, HttpMethod.Post, $"{fase}/convocacoes-da-analise/consulta",
            new { analiseId = bancas.Bancas[0] });
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Single();
    }

    private static string?[] Codigos(JsonElement item, string propriedade) =>
        [.. item.GetProperty(propriedade).EnumerateArray().Select(static motivo => motivo.GetProperty("codigo").GetString())];

    private static Task<int> RevogarDesignacaoAsync(CandidataInscritaDeTeste candidata, Guid banca) => candidata.ConsultarAsync(async db =>
    {
        DesignacaoNaBanca designacao = await db.Set<DesignacaoNaBanca>().SingleAsync(d => d.BancaId == banca);
        designacao.Revogar(new PessoaDaBanca("emissor", "autora"), new DateTimeOffset(2026, 2, 5, 12, 0, 0, TimeSpan.Zero))
            .IsSuccess.Should().BeTrue();
        return await db.SaveChangesAsync();
    });
}
