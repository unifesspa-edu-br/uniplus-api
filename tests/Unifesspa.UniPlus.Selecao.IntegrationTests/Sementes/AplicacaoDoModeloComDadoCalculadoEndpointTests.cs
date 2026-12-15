namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Sementes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class AplicacaoDoModeloComDadoCalculadoEndpointTests(CascadingFixture fixture)
{
    private readonly string _configuracao = $"configuracao-{Guid.NewGuid():N}";
    private readonly string _selecao = $"selecao-{Guid.NewGuid():N}";

    [Fact]
    public async Task Aplicar_RendaQueOProcessoNaoCalcula_RecusaComMensagem()
    {
        Guid modelo = await CriarModeloAsync(inscricao: true);
        Guid processo = await CriarProcessoAsync();
        using HttpResponseMessage resposta = await AplicarAsync(processo, modelo, "INSCRICAO");
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("message").GetString())
            .Should().Contain("O modelo cita o dado 'Renda familiar per capita' (dado calculado), que o processo não calcula: o sistema não tem cálculo para ele. Retire a citação ou use outro dado.");
    }

    [Fact]
    public async Task Aplicar_HabilitacaoQueCitaModalidadeDaConvocacao_Aceita()
    {
        Guid modelo = await CriarModeloAsync(inscricao: false);
        Guid processo = await CriarProcessoAsync();
        using HttpResponseMessage resposta = await AplicarAsync(processo, modelo, "HABILITACAO");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        await ConferirTermoAsync(processo);
    }

    private async Task ConferirTermoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = await banco.ProcessosSeletivos.AsNoTracking().Include(p => p.Formularios)
            .Include(p => p.TermosExigidos).SingleAsync(p => p.Id == processoId);
        TermoExigidoFormulario termo = processo.TermosExigidos.Should().ContainSingle().Which;
        termo.FormularioId.Should().Be(processo.FormularioDoCodigo("HABILITACAO")!.Id);
        termo.Codigo.Should().Be("CONSULTA_RENDA");
        termo.VersaoId.Should().Be(SementePsrMedicina2027.Termos[2].VersaoId);
        CondicaoDnf condicao = termo.Condicoes.Should().ContainSingle().Which;
        condicao.Dado.Should().Be("MODALIDADE_CONVOCACAO");
        condicao.Operador.Should().Be(Operador.Igual);
        condicao.Valor.GetString().Should().Be("AC");
    }

    private async Task<Guid> CriarModeloAsync(bool inscricao)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoConfiguracao.ModelosFormularioManter.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, _configuracao, perfil, EscopoDaConcessao.DaInstituicao());
        using HttpResponseMessage resposta = await EnviarAsync(_configuracao, "/api/configuracao/admin/modelos-formulario", Modelo(inscricao));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Guid id = await resposta.Content.ReadFromJsonAsync<Guid>();
        using HttpResponseMessage ativacao = await EnviarAsync(_configuracao, $"/api/configuracao/admin/modelos-formulario/{id}/ativacao", null);
        ativacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await ativacao.Content.ReadAsStringAsync());
        return id;
    }

    private static object Modelo(bool inscricao) => new
    {
        codigo = $"TESTE_{Guid.NewGuid():N}".ToUpperInvariant(),
        declaracao = new { serveAFaseDeInscricao = inscricao, obrigatorio = true },
        descritivo = new { nome = "Modelo com dado calculado", descricao = (string?)null, tipoProcessoCodigo = (string?)null },
        conteudo = new { titulo = "Formulário", paginas = Paginas(), itens = new[] { Item(inscricao) }, termos = Termos(inscricao), pressupostos = Array.Empty<string>(), grupos = Array.Empty<object>() },
    };

    private static object[] Termos(bool inscricao) => inscricao ? [] :
    [new { codigo = "CONSULTA_RENDA", ordem = 0, termo = new { termoId = SementePsrMedicina2027.Termos[2].TermoId,
        versaoId = SementePsrMedicina2027.Termos[2].VersaoId },
        regras = new { exibicao = new[] { new[] { Condicao(false) } }, obrigatoriedade = new { tipo = "SEMPRE" } } }];

    private static object[] Paginas() =>
    [
        new { codigo = "DADOS", ordem = 0, tipo = "SECAO", bloco = (string?)null, apresentacao = new { titulo = "Dados" } },
        new { codigo = "REVISAO", ordem = 1, tipo = "BLOCO", bloco = "REVISAO_E_ACEITE", apresentacao = new { titulo = "Revisão" } },
    ];

    private static object Item(bool inscricao) => new
    {
        dadoCodigo = "QUILOMBOLA",
        ordem = 0,
        paginaCodigo = "DADOS",
        apresentacao = new { rotulo = "Quilombola", tipoDeCampo = "SIM_OU_NAO" },
        regras = new { exibicao = new[] { new[] { Condicao(inscricao) } }, obrigatoriedade = new { tipo = "SEMPRE" }, restricoes = Array.Empty<object>() },
    };

    private static object Condicao(bool inscricao) => inscricao
        ? new { dado = "RENDA_PER_CAPITA", operador = "MAIOR_IGUAL", valor = (object)1 }
        : new { dado = "MODALIDADE_CONVOCACAO", operador = "IGUAL", valor = (object)"AC" };

    private async Task<Guid> CriarProcessoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Processo {Guid.NewGuid()}",
            Origem = OrigemCandidatos.ImportacaoExterna,
            OrdemDaFaseDeResultado = 2,
            FasesAdicionais = [FormularioDeTeste.FaseDeInscricao(1), FaseHabilitacao()],
            Complementar = DeclararFormularios,
        };
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco, opcoes);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ProcessosConfigurar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, _selecao, perfil, EscopoDaConcessao.DaUnidade(processo.UnidadeAdministradoraOrigemId));
        return processo.Id;
    }

    private static void DeclararFormularios(ProcessoSeletivo processo)
    {
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, processo.CronogramaFases.Single(f => f.Codigo == "HABILITACAO").Id,
            titulo: null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).IsSuccess.Should().BeTrue();
        processo.FormularioDoCodigo("INSCRICAO")!.Declarado.FaseId.Should().Be(processo.CronogramaFases.Single(f => f.Codigo == "INSCRICAO").Id);
        processo.FormularioDoCodigo("HABILITACAO")!.Declarado.FaseId.Should().Be(processo.CronogramaFases.Single(f => f.Codigo == "HABILITACAO").Id);
    }

    private static FaseCronograma FaseHabilitacao() => FaseCronograma.Criar(ChaveLocal.Criar("chamadas").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NoEdital, false, false, false, false).ComChamadas(true),
        new DecisoesDeCronogramaDaFase(3, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), []).Value!;

    private Task<HttpResponseMessage> AplicarAsync(Guid processo, Guid modelo, string formulario) => EnviarAsync(_selecao,
        $"/api/selecao/admin/processos-seletivos/{processo}/formularios/aplicacoes-de-modelo", new { modeloId = modelo, formularioCodigo = formulario });

    private async Task<HttpResponseMessage> EnviarAsync(string conta, string caminho, object? corpo)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(caminho, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));
        if (corpo is not null) { request.Content = JsonContent.Create(corpo); }
        return await client.SendAsync(request);
    }
}
