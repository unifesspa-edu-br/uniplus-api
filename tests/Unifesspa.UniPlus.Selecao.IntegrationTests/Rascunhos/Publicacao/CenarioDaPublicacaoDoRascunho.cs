namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O que as suítes da publicação do rascunho repetem: a pessoa que configura e publica na unidade, um rascunho cujo documento é o de
/// um processo completo já exportado (com nome e identificador legível próprios), o documento do edital confirmado para o rascunho
/// e o envio da publicação.
/// </summary>
/// <remarks>
/// Sem cliente informado, o cenário cria um host com o Geo de Marabá e o descarta em <see cref="DisposeAsync"/>; quem cria o
/// cenário o descarta ao fim de cada teste, para que cada host feche as conexões com o banco. Com cliente informado, o host
/// é de quem o criou.
/// </remarks>
internal sealed class CenarioDaPublicacaoDoRascunho(CascadingFixture fixture, ClienteDoRascunhoDeTeste? cliente = null, bool comCicloDeRecurso = true, bool comNotaDoEnem = false) : IAsyncDisposable
{
    private static readonly string HashDoDocumento = string.Concat(Enumerable.Repeat("cd01234567", 7))[..64];

    private readonly WebApplicationFactory<HostAssemblyMarker>? _hostProprio = cliente is null
        ? ClienteDoRascunhoDeTeste.HostComGeo(fixture, new FakeConferenciaEnderecoGeo().ComMunicipio("1504208", "PA", "Marabá"))
        : null;

    public ClienteDoRascunhoDeTeste Cliente => cliente ?? new(fixture) { HostComGeoSubstituido = _hostProprio };

    /// <summary>O host que o cenário criou para si; nulo quando o cliente veio de fora.</summary>
    public WebApplicationFactory<HostAssemblyMarker>? HostProprio => _hostProprio;

    public ValueTask DisposeAsync() => _hostProprio?.DisposeAsync() ?? ValueTask.CompletedTask;

    /// <summary>O rascunho pronto, o documento do edital confirmado para ele e o documento da configuração que ele guarda.</summary>
    public sealed record RascunhoPronto(Guid Id, Guid DocumentoDoEditalId, JsonObject Documento);

    public async Task ConcederConfigurarEPublicarAsync(string contaId, Guid unidade)
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, contaId);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(
            fixture.Factory.Services, PermissaoSelecao.ProcessosConfigurar.Codigo, PermissaoSelecao.ProcessosPublicar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, contaId, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    /// <summary>
    /// Cria um rascunho com o documento de um processo completo: semeia e publica um processo pela via relacional, exporta a
    /// configuração dele, dá ao documento nome e identificador legível novos e o envia como rascunho da unidade do CEPS.
    /// </summary>
    public async Task<RascunhoPronto> CriarRascunhoCompletoAsync(string contaId, Action<JsonObject>? ajustar = null)
    {
        JsonObject documento = await ExportarDeUmProcessoCompletoAsync(contaId);
        ajustar?.Invoke(documento);
        Guid id = await Cliente.CriarComDocumentoAsync(contaId, documento.ToJsonString());

        return new RascunhoPronto(id, await ConfirmarDocumentoDoEditalAsync(id), documento);
    }

    public Task<HttpResponseMessage> PublicarAsync(string contaId, RascunhoPronto rascunho, string? ifMatch = "\"1\"", string? chave = null) =>
        Cliente.EnviarAsync(
            contaId, HttpMethod.Post, $"{ClienteDoRascunhoDeTeste.Rota}/{rascunho.Id}/publicacao", CorpoDaPublicacao(rascunho.DocumentoDoEditalId), ifMatch, chave ?? Guid.CreateVersion7().ToString("N"));

    public static string CorpoDaPublicacao(Guid documentoDoEditalId) => JsonSerializer.Serialize(new
    {
        numero = "001/2027",
        documentoEditalId = documentoDoEditalId,
        ato = new
        {
            orgao = "CEPS",
            serie = "EDITAL",
            ano = 2027,
            dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            assinante = "Diretor do CEPS",
            tipoAtoCodigo = "EDITAL_ABERTURA",
        },
    });

    /// <summary>Quantas linhas o banco tem do processo de identificador <paramref name="id"/>, da versão, do ato e da divulgação.</summary>
    public async Task<ContagemDaPublicacao> ContarAsync(Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return new ContagemDaPublicacao(
            await banco.ProcessosSeletivos.CountAsync(processo => processo.Id == id),
            await banco.VersoesConfiguracao.CountAsync(versao => versao.ProcessoSeletivoId == id),
            await banco.AtosDoProcesso.CountAsync(ato => ato.ProcessoSeletivoId == id),
            await banco.CertamesDivulgados.CountAsync(certame => certame.Id == id),
            await banco.RascunhosDeProcessosSeletivos.CountAsync(rascunho => rascunho.Id == id));
    }

    public sealed record ContagemDaPublicacao(int Processos, int Versoes, int Atos, int Divulgacoes, int Rascunhos);

    /// <summary>
    /// A configuração exportada de um processo publicado, sem os campos da publicação e com o nome informado e um identificador
    /// legível novo, para virar o documento de outro processo.
    /// </summary>
    internal async Task<JsonObject> ExportarParaNovoProcessoAsync(string contaId, Guid processoId, string nome)
    {
        using HttpResponseMessage exportada = await Cliente.EnviarAsync(
            contaId, HttpMethod.Get, $"/api/selecao/processos-seletivos/{processoId}/configuracao");
        string corpo = await exportada.Content.ReadAsStringAsync();
        exportada.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        JsonObject documento = SemOsCamposDaPublicacao(JsonNode.Parse(corpo)!.AsObject());
        documento["identificacao"]!["nome"] = nome;
        documento["identificacao"]!["identificadorLegivel"] = IdentificadoresDeTeste.NovoValor();

        return documento;
    }

    private async Task<JsonObject> ExportarDeUmProcessoCompletoAsync(string contaId)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId, string recursoCodigo) = await SemearProcessoCompletoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage publicada = await ApoioDaPublicacaoDoProcessoSeletivo.PostPublicarAsync(
            cliente, processoId, documentoId, ApoioDaPublicacaoDoProcessoSeletivo.MakeIdempotencyKey());
        publicada.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicada.Content.ReadAsStringAsync());
        JsonObject documento = await ExportarParaNovoProcessoAsync(contaId, processoId, $"Processo do rascunho {Guid.CreateVersion7()}");
        await PrepararCadastrosDoDocumentoAsync(documento, recursoCodigo);

        return documento;
    }

    private static void RetirarRecursoDaHomologacao(JsonObject documento)
    {
        JsonNode fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["regraDeHomologacao"] is not null)!;
        string formulario = fase["regraRecurso"]!["formularioCodigo"]!.GetValue<string>();
        fase.AsObject().Remove("regraRecurso");
        JsonArray publicacoes = fase["publicacoesPrevistas"]!.AsArray();
        publicacoes.Remove(publicacoes.Single(p => p!["papel"]!.GetValue<string>() == "PRELIMINAR"));
        JsonArray bancas = fase["bancasRequeridas"]!.AsArray();
        bancas.Remove(bancas.Single(b => b!["tipoBancaCodigo"]!.GetValue<string>() == "BANCA_ANALISE_RECURSOS"));
        JsonArray formularios = documento["formularios"]!.AsArray();
        formularios.Remove(formularios.Single(f => f!["codigo"]!.GetValue<string>() == formulario));
    }

    private async Task PrepararCadastrosDoDocumentoAsync(JsonObject documento, string codigo)
    {
        DeclararRecursoDeAtendimento(documento, codigo);
        await VincularOfertaDoCadastroAsync(documento);
        if (!comCicloDeRecurso)
            RetirarRecursoDaHomologacao(documento);
    }

    private static void DeclararRecursoDeAtendimento(JsonObject documento, string codigo) =>
        documento["atendimento"] = new JsonObject
        {
            ["recursos"] = new JsonArray(new JsonObject { ["recursoCodigo"] = codigo }),
        };

    private async Task VincularOfertaDoCadastroAsync(JsonObject documento)
    {
        string oferta = await OfertaDoCadastroDeTeste.SemearAsync(fixture.Factory.Services, UnidadesDeTeste.Ceps.OrigemId);
        foreach (JsonNode? distribuicao in documento["distribuicaoVagas"]?.AsArray() ?? [])
        {
            distribuicao!["ofertaCursoCodigo"] = oferta;
        }

    }

    private async Task<(Guid ProcessoId, Guid DocumentoId, string RecursoCodigo)> SemearProcessoCompletoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco, await OpcoesDoProcessoCompletoAsync(banco));

        return (processo.Id, documento.Id, processo.AtendimentoEspecializado!.Recursos.Single().RecursoCodigo);
    }

    // O processo que confirma o retorno do INEP precisa de etapa com a nota do ENEM; os demais seguem sem ela.
    private async Task<OpcoesDoProcessoSeletivoPublicavel> OpcoesDoProcessoCompletoAsync(UniPlusDbContext banco)
    {
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Origem do documento {Guid.CreateVersion7()}",
            UnidadeAdministradoraOrigemId = UnidadesDeTeste.Ceps.OrigemId,
            ComDadosDaInscricao = true,
            FasesAdicionais = comNotaDoEnem ? [] : [FaseDeInscricaoNoMesmoMomento()],
            ComCicloDeRecurso = true,
        };

        return comNotaDoEnem ? await ProcessoDoEnemPublicadoDeTeste.ComNotaDoEnemAsync(banco, opcoes) : opcoes;
    }

    private static FaseCronograma FaseDeInscricaoNoMesmoMomento() =>
        FaseDoCronogramaPublicavelDeTeste.Criar(
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
            2, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), noMesmoMomentoDaAnterior: true);

    private static JsonObject SemOsCamposDaPublicacao(JsonObject documento)
    {
        foreach (string campo in new[] { "id", "versao", "publicadoEm" })
        {
            documento.Remove(campo);
        }

        return documento;
    }

    private async Task<Guid> ConfirmarDocumentoDoEditalAsync(Guid rascunhoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            rascunhoId, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, HashDoDocumento, TimeProvider.System).IsSuccess.Should().BeTrue();
        await banco.DocumentosAPublicar.AddAsync(documento);
        await banco.SaveChangesAsync();

        return documento.Id;
    }
}
