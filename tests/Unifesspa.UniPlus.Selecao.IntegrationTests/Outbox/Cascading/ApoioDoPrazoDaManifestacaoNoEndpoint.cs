namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Publica pela rota um processo com a habilitação organizada em chamadas, conduzida pelo CEPS, e a fase de resultado, sem
/// chamadas, conduzida pelo CGA. A unidade dona do processo não é nenhuma das duas. Chama as rotas do prazo como a persona.
/// </summary>
internal sealed class ApoioDoPrazoDaManifestacaoNoEndpoint(CascadingFixture fixture)
{
    internal sealed record Publicado(Guid ProcessoId, Guid UnidadeDona, Guid FaseComChamadas, Guid FaseSemChamadas)
    {
        internal string Rota(int chamada, Guid? faseId = null) => DaChamada(chamada, faseId) + "/prazo-da-manifestacao";

        internal string RotaDasManifestacoes(int chamada, Guid? faseId = null) => DaChamada(chamada, faseId) + "/manifestacoes-de-interesse";

        private string DaChamada(int chamada, Guid? faseId) =>
            $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{faseId ?? FaseComChamadas}/chamadas/{chamada}";
    }

    internal Task<Publicado> PublicarAsync(string? manifestacao = "UMA_VEZ") => PublicarComOpcoesAsync(Opcoes(manifestacao));

    /// <summary>Publica o processo também com a matrícula organizada em chamadas, conduzida pelo CGA.</summary>
    internal async Task<(Publicado Publicado, Guid Matricula)> PublicarComDuasFasesEmChamadasAsync()
    {
        Publicado publicado = await PublicarComOpcoesAsync(ComMatriculaEmChamadas(Opcoes("UMA_VEZ")));
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return (publicado, (await FaseAsync(db, publicado.ProcessoId, "MATRICULA")).Id);
    }

    /// <summary>A chave da habilitação, a fase em que os testes gravam o prazo direto no banco.</summary>
    internal static async Task<ChaveLocal> ChaveDaHabilitacaoAsync(UniPlusDbContext db, Guid processoId) =>
        (await FaseAsync(db, processoId, "HABILITACAO")).Chave;

    private async Task<Publicado> PublicarComOpcoesAsync(OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Publicado publicado, Guid documentoId) = await SemearAsync(opcoes);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, publicado.ProcessoId, documentoId);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return publicado;
    }

    /// <summary>Deixa a pessoa só com as duas permissões da manifestação e as de dados pedidas, na unidade informada.</summary>
    internal Task ConcederAsync(string contaId, Guid unidadeId, params PermissaoSelecao[] dados) =>
        ConcederSoAsync(contaId, unidadeId,
            [PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo, PermissaoSelecao.ManifestacoesDeInteresseConsultar, .. dados]);

    /// <summary>Deixa a pessoa só com as permissões informadas, na unidade informada.</summary>
    internal async Task ConcederSoAsync(string contaId, Guid unidadeId, params PermissaoSelecao[] permissoes)
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, contaId);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(
            fixture.Factory.Services, [.. permissoes.Select(static permissao => permissao.Codigo)]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, contaId, perfil, EscopoDaConcessao.DaUnidade(unidadeId));
    }

    internal async Task<HttpResponseMessage> DefinirAsync(string? contaId, string rota, object corpo)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Put, contaId, rota);
        pedido.Content = JsonContent.Create(corpo);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await EnviarAsync(pedido);
    }

    /// <summary>Consulta a rota como a pessoa, no host do teste ou em outro, com algum serviço trocado.</summary>
    internal async Task<HttpResponseMessage> ConsultarAsync(string? contaId, string rota, WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Get, contaId, rota);
        return await EnviarAsync(pedido, host);
    }

    /// <summary>Os prazos do processo, do primeiro ao último gravado.</summary>
    internal async Task<IReadOnlyList<PrazoDaManifestacaoDeInteresse>> GravadosAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().PrazosDaManifestacaoDeInteresse.AsNoTracking()
            .Where(prazo => prazo.ProcessoSeletivoId == processoId).OrderBy(static prazo => prazo.DefinidoEm).ToListAsync();
    }

    /// <summary>Os pares de campo e código de <c>errors[]</c>, na ordem da resposta.</summary>
    internal static async Task<IReadOnlyList<(string? Campo, string? Codigo)>> RecusasAsync(HttpResponseMessage resposta)
    {
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return [.. problema.RootElement.GetProperty("errors").EnumerateArray().Select(static erro =>
            (erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, erro.GetProperty("code").GetString()))];
    }

    internal static async Task<string?> CodigoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return problema.RootElement.GetProperty("code").GetString();
    }

    private static async Task<FaseCronograma> FaseAsync(UniPlusDbContext db, Guid processoId, string codigo) =>
        (await db.ProcessosSeletivos.AsNoTracking().Include(static processo => processo.CronogramaFases)
            .SingleAsync(processo => processo.Id == processoId))
            .CronogramaFases.Single(fase => fase.Codigo == codigo);

    private async Task<(Publicado Publicado, Guid DocumentoId)> SemearAsync(OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, opcoes);
        Guid comChamadas = processo.CronogramaFases.Single(static fase => fase.Codigo == "HABILITACAO").Id;
        Guid semChamadas = processo.CronogramaFases.Single(static fase => fase.Codigo == "RESULTADO_FINAL").Id;
        return (new(processo.Id, processo.UnidadeAdministradoraOrigemId, comChamadas, semChamadas), documento.Id);
    }

    private static OpcoesDoProcessoSeletivoPublicavel Opcoes(string? manifestacao) => new()
    {
        Nome = $"Prazo da manifestação de interesse {Guid.CreateVersion7()}",
        UnidadeResponsavel = UnidadesDeTeste.Cga,
        FasesAdicionais =
        [
            FaseEmChamadas("HABILITACAO", 2, 2),
        ],
        Complementar = processo => Complementar(processo, manifestacao),
    };

    // A fase organizada em chamadas só publica com um formulário obrigatório ligado a ela.
    private static void Complementar(ProcessoSeletivo processo, string? manifestacao)
    {
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.Habilitacao,
            processo.CronogramaFases.Single(static fase => fase.Codigo == "HABILITACAO").Id, obrigatorio: true);
        processo.DefinirManifestacaoDeInteresse(manifestacao).IsSuccess.Should().BeTrue();
    }

    private static OpcoesDoProcessoSeletivoPublicavel ComMatriculaEmChamadas(OpcoesDoProcessoSeletivoPublicavel opcoes) => opcoes with
    {
        FasesAdicionais =
        [
            .. opcoes.FasesAdicionais,
            FaseEmChamadas("MATRICULA", 3, 3, UnidadesDeTeste.Cga),
        ],
        Complementar = processo =>
        {
            opcoes.Complementar?.Invoke(processo);
            processo.DefinirFormularioSemConjuntoBasico(
                "MATRICULA", processo.CronogramaFases.Single(static fase => fase.Codigo == "MATRICULA").Id, obrigatorio: true);
        },
    };

    /// <summary>A fase organizada em chamadas, com dez dias no mês de 2026 informado; sem unidade, é a do CEPS.</summary>
    private static FaseCronograma FaseEmChamadas(string codigo, int ordem, int mes, UnidadeResponsavelSnapshot? unidade = null) =>
        FaseDoCronogramaPublicavelDeTeste.Criar(
            FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital(codigo).ComChamadas(true),
            ordem, new(2026, mes, 1, 0, 0, 0, TimeSpan.Zero), new(2026, mes, 10, 0, 0, 0, TimeSpan.Zero), unidade: unidade);

    private static HttpRequestMessage Pedido(HttpMethod metodo, string? contaId, string rota)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        if (contaId is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, contaId);
        }

        return pedido;
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage pedido, WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using HttpClient cliente = (host ?? fixture.Factory).CreateClient();
        return await cliente.SendAsync(pedido);
    }
}
