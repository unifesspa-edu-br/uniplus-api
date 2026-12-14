namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Sementes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class AplicacaoDoModeloComModalidadeEndpointTests(CascadingFixture fixture)
{
    private readonly string _contaConfiguracao = $"modelo-modalidade-configuracao-{Guid.NewGuid():N}";
    private readonly string _contaSelecao = $"modelo-modalidade-selecao-{Guid.NewGuid():N}";

    [Theory]
    [InlineData(false, "uniplus.selecao.aplicacao_de_modelo.sem_distribuicao_de_vagas")]
    [InlineData(true, "O valor 'AC_PCD — Ampla concorrência, ação afirmativa da Unifesspa para pessoas com deficiência' da condição sobre 'MODALIDADE' não está entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição.")]
    public async Task Aplicar_ModalidadeSemOferta_RecusaCom422(bool comDistribuicao, string detalhe)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, _contaConfiguracao, PermissaoConfiguracao.ModelosFormularioManter.Codigo);
        Guid modelo = await CriarModeloAsync();
        (Guid processo, Guid unidade) = await CriarProcessoAsync(comDistribuicao);
        await ConcederPermissaoDeSelecaoAsync(unidade);
        using HttpResponseMessage resposta = await EnviarAsync(_contaSelecao, HttpMethod.Post,
            $"/api/selecao/admin/processos-seletivos/{processo}/formularios/aplicacoes-de-modelo", new { modeloId = modelo, formularioCodigo = "INSCRICAO" });
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(erro => erro.GetProperty(comDistribuicao ? "message" : "code").GetString())
            .Should().Contain(detalhe);
    }

    private async Task ConcederPermissaoDeSelecaoAsync(Guid unidade)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ProcessosConfigurar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, _contaSelecao, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private async Task<Guid> CriarModeloAsync()
    {
        using HttpResponseMessage resposta = await EnviarAsync(_contaConfiguracao, HttpMethod.Post, "/api/configuracao/admin/modelos-formulario", Modelo());
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Guid id = await resposta.Content.ReadFromJsonAsync<Guid>();
        using HttpResponseMessage ativacao = await EnviarAsync(_contaConfiguracao, HttpMethod.Post, $"/api/configuracao/admin/modelos-formulario/{id}/ativacao", null);
        ativacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await ativacao.Content.ReadAsStringAsync());
        return id;
    }

    private static object Modelo() => new
    {
        codigo = $"TESTE_{Guid.NewGuid():N}".ToUpperInvariant(),
        declaracao = new { serveAFaseDeInscricao = true, obrigatorio = true },
        descritivo = new { nome = "Modelo com modalidade", descricao = (string?)null, tipoProcessoCodigo = (string?)null },
        conteudo = new { titulo = "Inscrição", paginas = Paginas(), itens = new[] { Item() }, termos = Array.Empty<object>(), pressupostos = Array.Empty<string>(), grupos = Array.Empty<object>() },
    };

    private static object[] Paginas() =>
    [
        new { codigo = "DADOS", ordem = 0, tipo = "SECAO", bloco = (string?)null, apresentacao = new { titulo = "Dados" } },
        new { codigo = "REVISAO", ordem = 1, tipo = "BLOCO", bloco = "REVISAO_E_ACEITE", apresentacao = new { titulo = "Revisão" } },
    ];

    private static object Item() => new
    {
        dadoCodigo = "QUILOMBOLA",
        ordem = 0,
        paginaCodigo = "DADOS",
        apresentacao = new { rotulo = "Quilombola", tipoDeCampo = "SIM_OU_NAO" },
        regras = new { exibicao = new[] { new[] { new { dado = "MODALIDADE", operador = "ALGUM_DE", valor = new[] { "AC_PCD" } } } }, obrigatoriedade = new { tipo = "SEMPRE" }, restricoes = Array.Empty<object>() },
    };

    private async Task<(Guid Processo, Guid Unidade)> CriarProcessoAsync(bool comDistribuicao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if (comDistribuicao)
        {
            (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Processo {Guid.NewGuid()}", Origem = OrigemCandidatos.InscricaoPropria });
            return (processo.Id, processo.UnidadeAdministradoraOrigemId);
        }

        return await CriarProcessoSemDistribuicaoAsync(banco);
    }

    private static async Task<(Guid Processo, Guid Unidade)> CriarProcessoSemDistribuicaoAsync(UniPlusDbContext banco)
    {
        ProcessoSeletivo novo = ProcessoSeletivo.Criar($"Processo {Guid.NewGuid()}", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());
        novo.DefinirCronogramaFases([FormularioDeTeste.FaseDeInscricao(1, comPublicacao: false)], [], new([])).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(novo);
        banco.Add(novo);
        await banco.SaveChangesAsync();
        return (novo.Id, novo.UnidadeAdministradoraOrigemId);
    }

    private async Task<HttpResponseMessage> EnviarAsync(string conta, HttpMethod metodo, string caminho, object? corpo)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(metodo, new Uri(caminho, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));
        if (corpo is not null) { request.Content = JsonContent.Create(corpo); }
        return await client.SendAsync(request);
    }
}
