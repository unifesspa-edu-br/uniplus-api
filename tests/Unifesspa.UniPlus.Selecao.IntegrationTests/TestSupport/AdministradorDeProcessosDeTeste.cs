namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// Dá ao administrador anônimo dos testes de endpoint a concessão que o acesso ao processo exige, do jeito que a
/// produção dá: grava a concessão de um perfil, com escopo na unidade do processo da requisição. O token dos testes só
/// identifica a pessoa, e as permissões do processo valem por unidade — sem isto, cada teste que opera um processo
/// precisaria conceder à mão o perfil na unidade que o seu semeador sorteou.
/// </summary>
/// <remarks>
/// Só vale para a requisição que traz o papel <c>plataforma-admin</c> e nenhuma identidade nomeada: as personas dos
/// cenários de acesso (que enviam o seu <c>contaId</c>) e quem não traz o papel ficam como o token as descreve, sem
/// concessão alguma.
/// </remarks>
internal static partial class AdministradorDeProcessosDeTeste
{
    private const string PapelDeAdministrador = "plataforma-admin";
    private const string ContaIdDoAdministradorAnonimo = "test-user-id";

    public static IServiceCollection AdicionarAdministradorDeProcessosDeTeste(this IServiceCollection services)
    {
        services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<PerfilDoAdministrador, PerfilDoAdministrador>());
        services.AcrescentarAoConjuntoDeRegistros(ServiceDescriptor.Singleton<IStartupFilter, ConcessaoNaUnidade>());
        return services;
    }

    [GeneratedRegex(@"/processos-seletivos(?:/(?<id>[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}))?(?:/|$)")]
    private static partial Regex RotaDoProcesso();

    private sealed class PerfilDoAdministrador
    {
        private readonly Lock _trava = new();
        private Task<Guid>? _perfilId;

        public Task<Guid> ObterAsync(IServiceProvider services)
        {
            lock (_trava)
            {
                return _perfilId ??= ConcessoesDeTeste.CriarPerfilAsync(
                    services,
                    PermissaoSelecao.ProcessosConfigurar.Codigo,
                    PermissaoSelecao.ProcessosPublicar.Codigo,
                    PermissaoSelecao.ProcessosAcompanhar.Codigo,
                    PermissaoSelecao.EnviosInepGerar.Codigo,
                    PermissaoSelecao.NotasEnemImportar.Codigo,
                    PermissaoSelecao.EnviosDoInepConsultar.Codigo,
                    PermissaoSelecao.LotesDoRetornoDoInepConsultar.Codigo,
                    PermissaoSelecao.NotasEnemResolverConflito.Codigo);
            }
        }
    }

    private sealed class ConcessaoNaUnidade : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (contexto, proximo) =>
            {
                if (EhOAdministradorAnonimo(contexto.Request) && await UnidadeDaRequisicaoAsync(contexto) is { } unidade)
                {
                    Guid perfil = await contexto.RequestServices.GetRequiredService<PerfilDoAdministrador>()
                        .ObterAsync(contexto.RequestServices);
                    await ConcessoesDeTeste.ConcederAsync(
                        contexto.RequestServices, ContaIdDoAdministradorAnonimo, perfil, EscopoDaConcessao.DaUnidade(unidade));
                }

                await proximo();
            });
            next(app);
        };

        private static bool EhOAdministradorAnonimo(HttpRequest requisicao) =>
            !requisicao.Headers.ContainsKey(TestAuthHandler.UserIdHeader)
            && requisicao.Headers[TestAuthHandler.RolesHeader].ToString()
                .Split(',', StringSplitOptions.TrimEntries).Contains(PapelDeAdministrador);

        private static async Task<Guid?> UnidadeDaRequisicaoAsync(HttpContext contexto)
        {
            Match rota = RotaDoProcesso().Match(contexto.Request.Path.Value ?? string.Empty);
            if (!rota.Success)
            {
                return null;
            }

            if (rota.Groups["id"].Success)
            {
                return await UnidadeDoProcessoAsync(contexto, Guid.Parse(rota.Groups["id"].Value));
            }

            return HttpMethods.IsPost(contexto.Request.Method)
                ? await UnidadeDaCriacaoAsync(contexto.Request)
                : null;
        }

        private static async Task<Guid?> UnidadeDoProcessoAsync(HttpContext contexto, Guid processoId)
        {
            await using AsyncServiceScope escopo = contexto.RequestServices.CreateAsyncScope();
            return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos
                .AsNoTracking()
                .Where(p => p.Id == processoId)
                .Select(p => (Guid?)p.UnidadeAdministradoraOrigemId)
                .FirstOrDefaultAsync();
        }

        private static async Task<Guid?> UnidadeDaCriacaoAsync(HttpRequest requisicao)
        {
            // O endpoint ainda vai ler o corpo depois da concessão.
            requisicao.EnableBuffering();
            using JsonDocument corpo = await JsonDocument.ParseAsync(requisicao.Body);
            requisicao.Body.Position = 0;
            return corpo.RootElement.ValueKind == JsonValueKind.Object
                && corpo.RootElement.TryGetProperty("unidadeAdministradoraOrigemId", out JsonElement unidade)
                && unidade.TryGetGuid(out Guid unidadeId)
                    ? unidadeId
                    : null;
        }
    }
}
