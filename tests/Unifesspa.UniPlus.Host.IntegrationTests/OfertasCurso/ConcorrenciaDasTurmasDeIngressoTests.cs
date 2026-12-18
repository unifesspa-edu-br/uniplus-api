namespace Unifesspa.UniPlus.Host.IntegrationTests.OfertasCurso;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Perfis;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoHostCollection.Name)]
public sealed class ConcorrenciaDasTurmasDeIngressoTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_turmas_concorrentes";

    [Theory]
    [InlineData("vagas", HttpStatusCode.UnprocessableEntity)]
    [InlineData("numero", HttpStatusCode.Conflict)]
    [InlineData("nome", HttpStatusCode.Conflict)]
    public async Task Criar_DuasOperacoesConcorrentes_UmaVence(string disputa, HttpStatusCode recusa)
    {
        OfertaCurso oferta = await SemearOfertaAsync(disputa == "vagas" ? 30 : 100);
        HttpResponseMessage[] respostas = await DisputarAsync(oferta.Id, disputa);
        try
        {
            respostas.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.Created, recusa]);
            await ConferirCodigoDaDisputaAsync(respostas, disputa);
            await ConferirPersistenciaAsync(oferta.Id);
        }
        finally
        {
            foreach (HttpResponseMessage resposta in respostas)
                resposta.Dispose();
        }
    }

    private static async Task ConferirCodigoDaDisputaAsync(HttpResponseMessage[] respostas, string disputa)
    {
        string sufixo = disputa switch
        {
            "vagas" => "vagas_do_ano_acima_das_autorizadas",
            "numero" => "numero_ja_em_uso_no_ano",
            _ => "nome_ja_em_uso_no_periodo",
        };
        HttpResponseMessage recusa = respostas.Single(r => r.StatusCode != HttpStatusCode.Created);
        JsonElement problema = await recusa.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be($"uniplus.configuracao.turma_de_ingresso.{sufixo}");
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Escrita_SemPermissao_Retorna403AntesDaBusca(string metodo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = PedidoSemPermissao(metodo);

        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static HttpRequestMessage PedidoSemPermissao(string metodo)
    {
        string caminho = $"/api/configuracao/admin/ofertas-curso/{Guid.NewGuid()}/turmas";
        if (metodo != "POST")
            caminho += $"/{Guid.NewGuid()}";
        HttpRequestMessage pedido = new(new HttpMethod(metodo), new Uri(caminho, UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "conta_ficticia_sem_turmas");
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (metodo != "DELETE")
            pedido.Content = JsonContent.Create(new { numero = 1, nome = "Entrada", anoDeIngresso = 2027, periodoDeIngresso = 2, totalDeVagas = 1, identificadorDoCurriculoNoSistemaAcademico = "curriculo" });
        return pedido;
    }

    [Fact]
    public async Task AlterarOfertaECriarTurma_OperacoesConcorrentes_RespeitamLimite()
    {
        OfertaCurso oferta = await SemearOfertaAsync(30);
        HttpResponseMessage[] respostas = await DisputarLimiteAsync(oferta);
        try
        {
            respostas.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(1);
            respostas.Count(r => r.StatusCode is HttpStatusCode.Created or HttpStatusCode.NoContent).Should().Be(1);
            await ConferirCodigoDoLimiteAsync(respostas);
            await ConferirLimitePersistidoAsync(oferta.Id);
        }
        finally
        {
            foreach (HttpResponseMessage resposta in respostas)
                resposta.Dispose();
        }
    }

    private static async Task ConferirCodigoDoLimiteAsync(HttpResponseMessage[] respostas)
    {
        HttpResponseMessage recusa = respostas.Single(r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await recusa.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().BeOneOf(
            "uniplus.configuracao.turma_de_ingresso.vagas_do_ano_acima_das_autorizadas",
            "uniplus.configuracao.oferta_curso.vagas_anuais_abaixo_das_turmas");
    }

    private async Task<HttpResponseMessage[]> DisputarLimiteAsync(OfertaCurso oferta)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        await using TransacaoRetidaDeTeste trava = await TransacaoRetidaDeTeste.AbrirAsync(fixture.Factory.Services);
        await TravarOfertaAsync(trava, oferta.Id);
        Task<HttpResponseMessage> turma = EnviarAsync(cliente, oferta.Id, 1, "Entrada um", 20);
        Task<HttpResponseMessage> ofertaAlterada = AlterarLimiteAsync(cliente, oferta);
        await trava.AguardarBloqueioAsync(2);
        await trava.ConfirmarAsync();
        return await Task.WhenAll(turma, ofertaAlterada);
    }

    private static async Task<HttpResponseMessage> AlterarLimiteAsync(HttpClient cliente, OfertaCurso oferta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Put, new Uri($"/api/configuracao/admin/ofertas-curso/{oferta.Id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { id = oferta.Id, codigo = oferta.Codigo, programaDeOferta = "REGULAR", regimeDeFuncionamento = "EXTENSIVO", regimeDeTurno = "REGULAR", turnos = new[] { "MATUTINO" }, vagasAnuaisAutorizadas = 10 });
        return await cliente.SendAsync(pedido);
    }

    private async Task ConferirLimitePersistidoAsync(Guid ofertaId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OfertaCurso oferta = await banco.Set<OfertaCurso>().Include(o => o.TurmasDeIngresso).SingleAsync(o => o.Id == ofertaId);
        oferta.TurmasDeIngresso.Sum(t => t.TotalDeVagas).Should().BeLessThanOrEqualTo(oferta.VagasAnuaisAutorizadas!.Value);
    }

    private async Task<HttpResponseMessage[]> DisputarAsync(Guid ofertaId, string disputa)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        await using TransacaoRetidaDeTeste trava = await TransacaoRetidaDeTeste.AbrirAsync(fixture.Factory.Services);
        await TravarOfertaAsync(trava, ofertaId);
        Task<HttpResponseMessage> primeira = EnviarAsync(cliente, ofertaId, 1, "Entrada um", 20);
        Task<HttpResponseMessage> segunda = EnviarAsync(cliente, ofertaId, disputa == "numero" ? 1 : 2, disputa == "nome" ? "entrada um" : "Entrada dois", 20);
        await trava.AguardarBloqueioAsync(2);
        await trava.ConfirmarAsync();
        return await Task.WhenAll(primeira, segunda);
    }

    private async Task<OfertaCurso> SemearOfertaAsync(int vagas)
    {
        await ConcessaoParaManterCadastro.ConcederAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.OfertasCursoManter);
        string sufixo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        Curso curso = Curso.Criar($"CUR_{sufixo}", "Curso de teste", "Bacharelado", "Graduação", null).Value!;
        LocalOferta local = LocalOferta.Criar(new("CAMPUS_SEDE", null, "1504208", "Marabá", "PA", null, null), DateTimeOffset.UtcNow).Value!;
        UnidadeOfertante unidade = UnidadeOfertante.Criar(Guid.NewGuid(), "FACET", "Faculdade de teste", "Faculdade").Value!;
        OfertaCurso oferta = OfertaCurso.Criar(curso.Id, local.Id, unidade,
            new DeclaracaoDaOfertaDeCurso($"OFC_{sufixo}", "REGULAR", null, "EXTENSIVO", "REGULAR", ["MATUTINO"], VagasAnuaisAutorizadas: vagas)).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(curso, local, oferta);
        await banco.SaveChangesAsync();
        return oferta;
    }

    private static async Task TravarOfertaAsync(TransacaoRetidaDeTeste trava, Guid ofertaId)
    {
        UniPlusDbContext banco = trava.Servicos.GetRequiredService<UniPlusDbContext>();
        await banco.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM configuracao.ofertas_de_curso WHERE id = {ofertaId} FOR NO KEY UPDATE");
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, Guid ofertaId, int numero, string nome, int vagas)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/configuracao/admin/ofertas-curso/{ofertaId}/turmas", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { numero, nome, anoDeIngresso = 2027, periodoDeIngresso = 2, totalDeVagas = vagas, identificadorDoCurriculoNoSistemaAcademico = "curriculo" });
        return await cliente.SendAsync(pedido);
    }

    private async Task ConferirPersistenciaAsync(Guid ofertaId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int quantidade = await banco.Set<TurmaDeIngresso>().CountAsync(t => t.OfertaCursoId == ofertaId);
        quantidade.Should().Be(1);
    }
}
