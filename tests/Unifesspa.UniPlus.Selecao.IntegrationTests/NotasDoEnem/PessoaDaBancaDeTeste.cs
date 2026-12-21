namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net.Http.Headers;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// Uma pessoa designada na banca do processo, com perfil e permissões escolhidos pelo teste, e a consulta feita em nome dela.
/// </summary>
internal static class PessoaDaBancaDeTeste
{
    internal static string CpfMascarado(PersonasDeTeste.PessoaFicticia pessoa) =>
        $"***.{pessoa.Cpf[3..6]}.{pessoa.Cpf[6..9]}-**";

    internal static async Task<string> PrepararPessoaAsync(CascadingFixture fixture, Cenario cenario, bool lotes, bool identificador)
    {
        string pessoa = $"pessoa.da.banca.{Guid.NewGuid():N}";
        List<string> permissoes = [PermissaoSelecao.DadosPublicosConsultar.Codigo, PermissaoSelecao.DadosInternosConsultar.Codigo];
        if (lotes) permissoes.Add(PermissaoSelecao.LotesDoRetornoDoInepConsultar.Codigo);
        if (identificador) permissoes.Add(PermissaoSelecao.DadosIdentificadoresConsultar.Codigo);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [.. permissoes]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        await DesignarAsync(fixture, cenario.Processo.ProcessoId, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa), FuncaoNaBanca.Integrante);
        return pessoa;
    }

    internal static async Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, string rota, string? pessoa)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, rota, papel: pessoa is null ? "plataforma-admin" : null);
        if (pessoa is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, pessoa);
        }
        return await cliente.SendAsync(pedido);
    }
}
