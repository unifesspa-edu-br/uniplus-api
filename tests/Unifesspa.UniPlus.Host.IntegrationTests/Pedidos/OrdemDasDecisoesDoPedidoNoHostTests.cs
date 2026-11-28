namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Duas decisões do mesmo pedido gravadas no mesmo microssegundo saem na ordem em que foram registradas, tanto na leitura
/// do pedido quanto no contrato, mesmo quando a registrada por último tem o identificador menor.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class OrdemDasDecisoesDoPedidoNoHostTests : PedidosDeConcessaoTestBase
{
    private const string Inserir = """
        INSERT INTO autorizacao.decisoes_do_pedido
            (id, pedido_id, etapa, resultado, decisor_emissor, decisor_conta_id, decisor_nome, instante, permissoes_avaliadas, sensibilidade_avaliada)
        VALUES ({0}, {1}, 'GESTOR', 'APROVADO', 'https://idp.test', {2}, {3}, {4}, ARRAY['selecao:processos:consultar'], 'INTERNO')
        """;

    private const string CopiarDaDecisaoDoGestor = """
        INSERT INTO autorizacao.decisoes_do_pedido
            (id, pedido_id, etapa, resultado, decisor_emissor, decisor_conta_id, decisor_nome, instante, permissoes_avaliadas, sensibilidade_avaliada)
        SELECT {0}, pedido_id, etapa, resultado, decisor_emissor, decisor_conta_id, decisor_nome, instante, permissoes_avaliadas || {1}, sensibilidade_avaliada
        FROM autorizacao.decisoes_do_pedido
        WHERE id = {2}
        """;

    private static readonly DateTimeOffset MesmoInstante = new DateTimeOffset(2027, 3, 10, 12, 0, 0, TimeSpan.Zero).AddTicks(1_234_560);

    public OrdemDasDecisoesDoPedidoNoHostTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    [Fact(DisplayName = "Com o mesmo instante, as decisões do pedido saem pela ordem de registro, e não pelo identificador")]
    public async Task MesmoInstante_PelaOrdemDeRegistro()
    {
        (Guid perfil, Guid unidade) = await PerfilEUnidadeAsync(sensivel: false);
        using HttpClient betina = Cliente(Betina);
        Guid pedido = await CriarAsync(betina, perfil, unidade, null);
        (Guid menor, Guid maior) = PorIdentificador(Guid.CreateVersion7(), Guid.CreateVersion7());
        await InserirAsync(pedido, maior, "Primeira decisão");
        await InserirAsync(pedido, menor, "Segunda decisão");

        PedidoDeConcessao lido = await LerPedidoAsync(pedido);
        JsonElement contrato = await LerAsync(betina, $"{Rota}/{pedido}");

        lido.Decisoes.Select(d => d.Id).Should().Equal(maior, menor);
        NomesDosDecisores(contrato).Should().Equal("Primeira decisão", "Segunda decisão");
        CamposDasDecisoes(contrato).Should().NotContain("ordemDeRegistro");
    }

    [Theory(DisplayName = "Entre aprovações do gestor no mesmo instante, a proteção de dados confere a gravada por último, em qualquer ordem de leitura")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MesmoInstante_ProtecaoConfereAUltimaGravada(bool alteradaPorUltimo)
    {
        Guid id = await NaProtecaoDeDadosAsync();
        DecisaoDoPedido primeira = (await LerPedidoAsync(id)).Decisoes.Single();
        string[] acrescimo = ["teste:laudos:consultar"];
        await CopiarNoMesmoInstanteAsync(primeira, alteradaPorUltimo ? [[], acrescimo] : [acrescimo, []]);

        PedidoDeConcessao invertido = await LerComDecisoesInvertidasAsync(id);
        Result<DesfechoDaAprovacao> decisaoNoDominio = AprovarComoProtecaoDeDados(invertido, primeira, DateTimeOffset.UtcNow);

        invertido.Decisoes.Select(static d => d.OrdemDeRegistro).Should().BeInDescendingOrder();
        using HttpResponseMessage resposta = await AprovarPelaProtecaoAsync(id);

        await ConferirOCaminhoDaAprovacaoAsync(decisaoNoDominio, resposta, alteradaPorUltimo);
    }

    [Fact(DisplayName = "A decisão ainda não gravada vem depois da gravada no mesmo instante, no contrato do pedido")]
    public async Task MesmoInstante_DecisaoNaoGravadaVemPorUltimo()
    {
        Guid id = await NaProtecaoDeDadosAsync();
        PedidoDeConcessao pedido = await LerPedidoAsync(id);
        DecisaoDoPedido gestor = pedido.Decisoes.Single();

        AprovarComoProtecaoDeDados(pedido, gestor, gestor.Instante).IsSuccess.Should().BeTrue();

        PedidoMapping.ToDto(pedido, null).Decisoes.Select(static d => d.Decisor.ContaId)
            .Should().Equal(Diogo.ContaId.ToString(), Marlene.ContaId.ToString());
    }

    private static Result<DesfechoDaAprovacao> AprovarComoProtecaoDeDados(PedidoDeConcessao pedido, DecisaoDoPedido gestor, DateTimeOffset instante) =>
        pedido.Aprovar(
            IdentidadeDe(Marlene),
            new PerfilAvaliado(gestor.PermissoesAvaliadas, gestor.SensibilidadeAvaliada, true, null),
            new ContextoDaAprovacao(HaRepresentanteVigente: true),
            instante);

    private static IEnumerable<string?> NomesDosDecisores(JsonElement contrato) =>
        contrato.GetProperty("decisoes").EnumerateArray().Select(static d => d.GetProperty("decisor").GetProperty("nome").GetString());

    private static IEnumerable<string> CamposDasDecisoes(JsonElement contrato) =>
        contrato.GetProperty("decisoes").EnumerateArray().SelectMany(static d => d.EnumerateObject()).Select(static p => p.Name);

    // O Postgres ordena o uuid pela forma textual, que é a ordem do desempate antigo pelo identificador.
    private static (Guid Menor, Guid Maior) PorIdentificador(Guid um, Guid outro) =>
        string.CompareOrdinal(um.ToString(), outro.ToString()) < 0 ? (um, outro) : (outro, um);

    private Task InserirAsync(Guid pedidoId, Guid decisaoId, string nome) =>
        ExecutarSqlAsync(Inserir, decisaoId, pedidoId, Diogo.ContaId.ToString(), nome, MesmoInstante);

    private async Task<PedidoDeConcessao> LerPedidoAsync(Guid pedidoId)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IPedidoDeConcessaoRepository>().ObterParaLeituraAsync(pedidoId))!;
    }

    // O pedido sensível de Betina para Leandro, aceito por ele e aprovado pelo gestor, aguardando a proteção de dados.
    private async Task<Guid> NaProtecaoDeDadosAsync()
    {
        (Guid perfil, Guid unidade) = await PerfilEUnidadeAsync(sensivel: true);
        using HttpClient betina = Cliente(Betina);
        Guid id = await CriarAsync(betina, perfil, unidade, Leandro);
        using HttpClient leandro = Cliente(Leandro);
        (await AceitarAsync(leandro, id)).StatusCode.Should().Be(HttpStatusCode.OK);
        using HttpClient diogo = await ClienteComPermissoesAsync(Diogo, AprovarFuncional);
        (await EnviarAsync(diogo, HttpMethod.Post, $"{Rota}/{id}/aprovacoes")).StatusCode.Should().Be(HttpStatusCode.OK);

        return id;
    }

    // Cada cópia repete a decisão do gestor no mesmo instante, com o acréscimo de permissões informado; o banco numera na ordem das inserções.
    private async Task CopiarNoMesmoInstanteAsync(DecisaoDoPedido original, string[][] acrescimosEmOrdem)
    {
        foreach (string[] acrescimo in acrescimosEmOrdem)
        {
            await ExecutarSqlAsync(CopiarDaDecisaoDoGestor, Guid.CreateVersion7(), acrescimo, original.Id);
        }
    }

    private async Task<PedidoDeConcessao> LerComDecisoesInvertidasAsync(Guid pedidoId)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().Pedidos.AsNoTracking()
            .Include(p => p.Decisoes.OrderByDescending(d => d.OrdemDeRegistro))
            .SingleAsync(p => p.Id == pedidoId);
    }

    private async Task<HttpResponseMessage> AprovarPelaProtecaoAsync(Guid pedidoId)
    {
        using HttpClient marlene = await ClienteComPermissoesAsync(Marlene, AprovarProtecaoDeDados);

        return await EnviarAsync(marlene, HttpMethod.Post, $"{Rota}/{pedidoId}/aprovacoes");
    }

    private static async Task ConferirOCaminhoDaAprovacaoAsync(
        Result<DesfechoDaAprovacao> decisaoNoDominio, HttpResponseMessage resposta, bool alteradaPorUltimo)
    {
        if (!alteradaPorUltimo)
        {
            decisaoNoDominio.IsSuccess.Should().BeTrue();
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);
            return;
        }

        decisaoNoDominio.Error!.Code.Should().Be(PedidoErrorCodes.PerfilAlterado);
        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "perfil_alterado");
    }
}
