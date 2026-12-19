namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class AutorizacaoDaDecisaoDoConflitoTests(CascadingFixture fixture)
{
    private const string CodigoDoProcessoInexistente = "uniplus.selecao.processo_seletivo.nao_encontrado";

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    public async Task Decidir_SemPermissaoOuDesignacao_RecusaAntesDoCorpo(bool designada, bool permissao, bool malformado)
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        string conta = await PrepararPessoaAsync(cenario, designada, permissao);
        using HttpResponseMessage resposta = await EnviarAsync(conta, Rota(cenario, ocorrencia), CorpoInvalido(malformado));
        await ConferirRecusaAsync(resposta, ocorrencia);
    }

    [Fact]
    public async Task Decidir_IntegranteComPermissao_GravaDecisao()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        string conta = await PrepararPessoaAsync(cenario, true, true);
        using HttpResponseMessage resposta = await EnviarAsync(conta, Rota(cenario, ocorrencia),
            JsonContent.Create(new { numeroDaLinha = 1, justificativa = "A escolha corresponde ao documento apresentado." }));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        (await DecisoesAsync(ocorrencia)).Should().ContainSingle();
    }

    [Theory]
    [InlineData("processo", true)]
    [InlineData("processo", false)]
    [InlineData("etapa", true)]
    [InlineData("etapa", false)]
    public async Task Decidir_ProcessoOuEtapaInexistente_RecusaAntesDoCorpo(string ausente, bool malformado)
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        string conta = await PrepararPessoaAsync(cenario, true, true);
        string rota = await RotaInexistenteAsync(cenario, ocorrencia, ausente);
        using HttpResponseMessage resposta = await EnviarAsync(conta, rota, CorpoInvalido(malformado));
        await ConferirRecusaAsync(resposta, ocorrencia);
    }

    private async Task<(Cenario, Guid)> PrepararConflitoAsync()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]);
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, arquivo);
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, RotaDosConflitos(cenario));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        return (cenario, documento.RootElement.EnumerateArray().Single().GetProperty("ocorrenciaId").GetGuid());
    }

    private async Task<string> PrepararPessoaAsync(Cenario cenario, bool designada, bool permissao)
    {
        string conta = $"integrante.ficticia.{Guid.NewGuid():N}";
        if (permissao) await ConcederAsync(conta);
        if (designada)
            await ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, cenario.Processo.ProcessoId,
                new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
        return conta;
    }

    private async Task ConcederAsync(string conta)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [PermissaoSelecao.NotasEnemResolverConflito.Codigo]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    private async Task<HttpResponseMessage> EnviarAsync(string conta, string rota, HttpContent corpo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative)) { Content = corpo };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private async Task ConferirRecusaAsync(HttpResponseMessage resposta, Guid ocorrencia)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be(CodigoDoProcessoInexistente);
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    private async Task<List<DecisaoDoConflitoDoInep>> DecisoesAsync(Guid ocorrencia)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await banco.Set<DecisaoDoConflitoDoInep>().AsNoTracking().Where(decisao => decisao.OcorrenciaId == ocorrencia).ToListAsync();
    }

    private static HttpContent CorpoInvalido(bool malformado) => malformado
        ? new StringContent("{", Encoding.UTF8, "application/json")
        : JsonContent.Create(new { numeroDaLinha = 1, justificativa = new string('a', 600) });

    private static string RotaDosConflitos(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);

    private static string Rota(Cenario cenario, Guid ocorrencia) =>
        $"{RotaDosConflitos(cenario)}/{ocorrencia}/cursos/{cenario.Processo.OfertaTecnologicaId}/decisoes";

    private async Task<string> RotaInexistenteAsync(Cenario cenario, Guid ocorrencia, string ausente)
    {
        string rota = Rota(cenario, ocorrencia);
        if (ausente == "processo")
            return rota.Replace(cenario.Processo.ProcessoId.ToString(), Guid.NewGuid().ToString(), StringComparison.Ordinal);
        Publicado outro = await SemearEPublicarSemDesignacaoAsync(fixture);
        return rota.Replace(cenario.Processo.EtapaDoEnemId.ToString(), outro.EtapaDoEnemId.ToString(), StringComparison.Ordinal);
    }
}
