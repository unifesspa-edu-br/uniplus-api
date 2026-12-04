namespace Unifesspa.UniPlus.Host.IntegrationTests.TiposFase;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeTipoFaseCitadoTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_tipo_fase";
    private static readonly Guid TipoId = Guid.Parse("f45e0000-0000-7000-8000-000000000001");

    [Fact]
    public async Task Remover_CitadoPorProcesso_RetornaConflitoEPreservaTipo()
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.TiposFaseManter.Codigo);
        string identificador = await SemearProcessoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_fase.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain("não publicado").And.NotContain(identificador);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaTipo()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, "conta_ficticia_sem_permissao");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/tipos-de-fase/{TipoId}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private static Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente) =>
        cliente.GetAsync(new Uri($"/api/configuracao/tipos-de-fase/{TipoId}", UriKind.Relative));

    private async Task<string> SemearProcessoAsync()
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
        DefinirFase(processo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<TipoFase>().AnyAsync(f => f.Id == TipoId)).Should().BeTrue();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        return identificador;
    }

    private static void DefinirFase(ProcessoSeletivo processo)
    {
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(TipoId, "INSCRICAO", OrigemDataFase.NaExecucao, false, false, true, false),
            new DecisoesDeCronogramaDaFase(1, null, null, new UnidadeResponsavelSnapshot(Guid.NewGuid(), "CEPS", "CEPS", "Centro")),
            new PublicacoesDaFase([], null), []).Value!;
        processo.DefinirCronogramaFases([fase], []).IsSuccess.Should().BeTrue();
    }
}
