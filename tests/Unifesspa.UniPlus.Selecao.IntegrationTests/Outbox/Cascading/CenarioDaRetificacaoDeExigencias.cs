namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

internal sealed class CenarioDaRetificacaoDeExigencias(InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDoProcessoParaEnvioDeDocumento _apoio = new(fixture);
    public ApoioDoProcessoParaEnvioDeDocumento Apoio => _apoio;
    public Guid ProcessoId { get; private set; }
    public Guid ExigenciaId { get; private set; }
    public Guid InscricaoId { get; private set; }
    public Guid ArquivoId { get; private set; }
    public JsonObject ExigenciaOriginal { get; private set; } = null!;
    public JsonObject RegraOriginal { get; private set; } = null!;
    public string Chave => ExigenciaOriginal["chave"]!.GetValue<string>();

    public async Task PrepararAsync()
    {
        (ProcessoId, _, ExigenciaId) = await _apoio.PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero));
        JsonObject documento = await DocumentoAsync();
        ExigenciaOriginal = (JsonObject)Exigencias(documento).Single(e => e!["chave"]!.GetValue<string>() == "documento_inscricao")!.DeepClone();
        RegraOriginal = (JsonObject)Regras(documento).Single(r => r!["exigenciaChave"]?.GetValue<string>() == Chave)!.DeepClone();
        await GravarArquivoAsync();
    }

    public async Task<JsonObject> DocumentoAsync()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (JsonObject documento, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, ProcessoId);
        return documento;
    }

    public async Task<HttpResponseMessage> RetificarAsync(JsonObject documento, Guid? edital = null)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid id = edital ?? await _apoio.DocumentoDaRetificacaoAsync(ProcessoId);
        return await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cliente, ProcessoId, id, documento, DateOnly.FromDateTime(fixture.Factory.Relogio.GetUtcNow().UtcDateTime));
    }

    public async Task RetificarComSucessoAsync(JsonObject documento)
    {
        using HttpResponseMessage resposta = await RetificarAsync(documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    public static JsonArray Exigencias(JsonObject documento) => documento["documentosExigidos"]!["exigencias"]!.AsArray();
    public static JsonArray Regras(JsonObject documento) => documento["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();

    public void Retirar(JsonObject documento)
    {
        JsonArray exigencias = Exigencias(documento);
        JsonArray regras = Regras(documento);
        exigencias.Remove(exigencias.Single(item => item!["chave"]!.GetValue<string>() == Chave));
        regras.Remove(regras.Single(item => item!["exigenciaChave"]?.GetValue<string>() == Chave));
    }

    public void Incluir(JsonObject documento, string chave)
    {
        JsonObject exigencia = (JsonObject)ExigenciaOriginal.DeepClone();
        JsonObject regra = (JsonObject)RegraOriginal.DeepClone();
        exigencia["chave"] = chave;
        regra["exigenciaChave"] = chave;
        Exigencias(documento).Add(exigencia);
        Regras(documento).Add(regra);
    }

    private async Task GravarArquivoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoId = await db.Inscricoes.Where(i => i.ProcessoSeletivoId == ProcessoId).Select(i => i.Id).SingleAsync();
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == InscricaoId && p.FormularioCodigo == FormulariosDoProcessoDeTeste.Inscricao).Select(p => p.Id).SingleAsync();
        DocumentoExigido exigencia = await db.Set<DocumentoExigido>().SingleAsync(e => e.Id == ExigenciaId);
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(InscricaoId, preenchimento, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), InscricaoId, exigencia, "application/pdf", 1024, fixture.Factory.Relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", fixture.Factory.Relogio).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        db.ApresentacoesDeDocumento.Add(apresentacao);
        db.ArquivosDaApresentacao.Add(arquivo);
        await db.SaveChangesAsync();
        ArquivoId = arquivo.Id;
    }

    public async Task<int> ArquivosGuardadosAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ArquivosDaApresentacao.CountAsync(a => a.Id == ArquivoId);
    }

    public async Task<ExigenciasDeclaradas> ExigenciasDaVersaoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == ProcessoId).OrderByDescending(v => v.NumeroVersao).FirstAsync();
        Result<EnvelopeReidratado> envelope = new EnvelopeCodec().Reidratar(versao);
        envelope.IsSuccess.Should().BeTrue(envelope.Error?.Message);
        return envelope.Value!.Configuracao.Exigencias;
    }

    public async Task<ResultadoDaComprovacao> AvaliarAsync(ExigenciasDeclaradas exigencias)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentosEnviadosDaInscricao documentos = new(new DocumentoDaInscricaoRepository(db), Inscricoes.CenarioDeInscricaoPublicada.CorrecoesSemPendencia(), escopo.ServiceProvider.GetRequiredService<Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes.PermissaoParaAlterarArquivosResolver>());
        ArquivosDaInscricao arquivos = await documentos.CarregarAsync(InscricaoId, null, CancellationToken.None);
        Result<ResultadoDaComprovacao> resultado = AvaliadorDaComprovacao.Resolver(RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(exigencias.RegrasDeComprovacao),
            new Dictionary<string, Unifesspa.UniPlus.Regras.ValueObjects.DadoResolvido>(StringComparer.Ordinal), arquivos.ApresentacoesVerificadas());
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    public async Task<IReadOnlyDictionary<Guid, string>> SituacoesDoRascunhoAsync()
    {
        using HttpResponseMessage resposta = await _apoio.EnviarComoCandidatoAsync(HttpMethod.Get, ProcessoId, null, true);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        JsonArray fases = JsonNode.Parse(corpo)!["avaliacao"]!["documentos"]!["fases"]!.AsArray();
        return fases.SelectMany(fase => fase!["documentos"]!.AsArray())
            .ToDictionary(item => item!["exigenciaId"]!.GetValue<Guid>(), item => item!["situacao"]!["codigo"]!.GetValue<string>());
    }

    public async Task<ContagensDaRetificacao> ContagensAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int processos = await db.ProcessosSeletivos.CountAsync(p => p.Id == ProcessoId);
        int versoes = await db.VersoesConfiguracao.CountAsync(v => v.ProcessoSeletivoId == ProcessoId);
        int atos = await db.AtosDoProcesso.CountAsync(a => a.ProcessoSeletivoId == ProcessoId);
        int exigencias = await db.Set<DocumentoExigido>().CountAsync(e => e.ProcessoSeletivoId == ProcessoId);
        int eventos = await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_outgoing_envelopes WHERE position(convert_to({ProcessoId.ToString("D")}, 'UTF8') in body) > 0").SingleAsync();
        return new(processos, versoes, atos, exigencias, eventos);
    }

    public async Task AguardarPublicacaoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid ato = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == ProcessoId).Select(v => v.AtoCriadorId).SingleAsync();
        await EstadoDaRetificacaoNoBanco.MensagensPendentesAssentadasAsync(fixture.Factory.Services, ProcessoId, ato);
    }

}

internal sealed record ContagensDaRetificacao(int Processos, int Versoes, int Atos, int Exigencias, int Eventos);
