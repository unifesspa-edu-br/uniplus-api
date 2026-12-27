namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O anexo do resultado, que o sistema gera, diante das rotas dos documentos enviados: quem pode publicar no processo não o lista, não o abre,
/// não o confirma, não o remove nem envia outro com a mesma finalidade.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class AnexoDoResultadoNasOperacoesComunsTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Pessoa = "pessoa.anexo.do.resultado";
    private const string CorpoDaConfirmacao = """{ "etag": "etag-de-teste" }""";

    private static readonly DateTimeOffset GeradoEm = new(2027, 1, 22, 14, 30, 0, TimeSpan.Zero);

    private readonly ClienteDoRascunhoDeTeste _cliente = new(fixture);

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Pessoa);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ProcessosPublicar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "A lista dos documentos do processo não traz o anexo do resultado")]
    public async Task Listar_SemFiltro_OmiteOAnexoDoResultado()
    {
        (Guid processo, Guid enviado, Guid gerado) = await PrepararAsync();

        using HttpResponseMessage resposta = await _cliente.EnviarAsync(Pessoa, HttpMethod.Get, Rota(processo));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        Guid[] listados = [.. (await ClienteDoRascunhoDeTeste.Corpo(resposta)).EnumerateArray().Select(static item => item.GetProperty("id").GetGuid())];
        listados.Should().Contain(enviado).And.NotContain(gerado);
    }

    [Fact(DisplayName = "O filtro pela finalidade do anexo do resultado é recusado")]
    public async Task Listar_FiltroDaFinalidadeDoSistema_Responde400()
    {
        (Guid processo, _, _) = await PrepararAsync();

        using HttpResponseMessage resposta = await _cliente.EnviarAsync(Pessoa, HttpMethod.Get, $"{Rota(processo)}?finalidade=ANEXO_DO_RESULTADO");

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.documento_a_publicar.filtro_de_finalidade_invalido");
    }

    [Fact(DisplayName = "O envio de um documento com a finalidade do anexo do resultado é recusado e nada é criado")]
    public async Task IniciarEnvio_FinalidadeDoSistema_Responde422()
    {
        (Guid processo, _, _) = await PrepararAsync();
        int antes = await ContarAsync(processo);

        using HttpResponseMessage resposta = await _cliente.EnviarAsync(Pessoa, HttpMethod.Post, Rota(processo),
            """{ "finalidade": "ANEXO_DO_RESULTADO", "nomeArquivo": "anexo.pdf", "tipoDeMidia": "application/pdf" }""", chave: Guid.CreateVersion7().ToString());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.documento_a_publicar.finalidade_invalida");
        (await ContarAsync(processo)).Should().Be(antes);
    }

    [Fact(DisplayName = "Abrir, confirmar e remover o anexo do resultado respondem como se ele não existisse, e ele continua igual")]
    public async Task AbrirConfirmarERemover_AnexoDoResultado_Responde404ComoInexistente()
    {
        (Guid processo, _, Guid gerado) = await PrepararAsync();

        await ConferirComoInexistenteAsync(processo, gerado, HttpMethod.Get, "/acesso");
        await ConferirComoInexistenteAsync(processo, gerado, HttpMethod.Post, "/confirmacao", CorpoDaConfirmacao);
        await ConferirComoInexistenteAsync(processo, gerado, HttpMethod.Delete, string.Empty);

        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        DocumentoAPublicar guardado = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>()
            .DocumentosAPublicar.AsNoTracking().SingleAsync(d => d.Id == gerado);
        (guardado.Situacao, guardado.ObjectKeyConfirmado).Should()
            .Be((StatusArquivoEnviado.Confirmado, $"selecao/anexos-do-resultado/{processo:D}/{gerado:D}/confirmado.pdf"));
        (await RemocoesPendentesDosDocumentos.ListarAsync(fixture.Factory.Services, processo)).Should().BeEmpty();
    }

    private static string Rota(Guid processo) => $"/api/selecao/processos-seletivos/{processo}/documentos-a-publicar";

    private async Task ConferirComoInexistenteAsync(Guid processo, Guid gerado, HttpMethod metodo, string operacao, string? corpo = null)
    {
        using HttpResponseMessage resposta = await PedirAsync(gerado);
        using HttpResponseMessage inexistente = await PedirAsync(Guid.CreateVersion7());

        (resposta.StatusCode, inexistente.StatusCode).Should().Be((HttpStatusCode.NotFound, HttpStatusCode.NotFound), $"{metodo} {operacao}");
        JsonNode.DeepEquals(await SemIdentificadoresDaRequisicaoAsync(resposta), await SemIdentificadoresDaRequisicaoAsync(inexistente))
            .Should().BeTrue($"{metodo} {operacao}");

        Task<HttpResponseMessage> PedirAsync(Guid documento) => _cliente.EnviarAsync(
            Pessoa, metodo, $"{Rota(processo)}/{documento}{operacao}", corpo, chave: corpo is null ? null : Guid.CreateVersion7().ToString());
    }

    private static async Task<JsonObject> SemIdentificadoresDaRequisicaoAsync(HttpResponseMessage resposta)
    {
        JsonObject corpo = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        corpo.Remove("instance");
        corpo.Remove("traceId");
        return corpo;
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await ClienteDoRascunhoDeTeste.Corpo(resposta);
        return corpo.GetProperty("code").GetString();
    }

    private async Task<int> ContarAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosAPublicar.CountAsync(d => d.ProcessoSeletivoId == processo);
    }

    private async Task<(Guid Processo, Guid Enviado, Guid Gerado)> PrepararAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar enviado) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Anexo do resultado {Guid.CreateVersion7()}", UnidadeAdministradoraOrigemId = UnidadesDeTeste.Ceps.OrigemId });
        DocumentoAPublicar gerado = DocumentoAPublicar.IniciarGerado(processo.Id, "Resultado preliminar – Anexo I", FormatoDeDocumento.Pdf, GeradoEm.AddMinutes(10));
        gerado.RegistrarGerado(2048, new string('a', 64), GeradoEm);
        db.DocumentosAPublicar.Add(gerado);
        await db.SaveChangesAsync();
        return (processo.Id, enviado.Id, gerado.Id);
    }
}
