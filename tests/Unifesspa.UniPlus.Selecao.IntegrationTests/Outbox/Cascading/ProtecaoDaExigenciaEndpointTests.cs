namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A proteção do tipo de documento na exigência, pelo HTTP e com versões de verdade: a exigência
/// copia a proteção do tipo ao ser gravada, a publicação e o fechamento da retificação recusam a
/// que comprova um dado mais protegido que o tipo, e reclassificar o tipo depois não muda o que a
/// exigência já copiou.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ProtecaoDaExigenciaEndpointTests
{
    private const string DadoSensivel = "QUILOMBOLA";
    private const string RecusaDeProtecao = "uniplus.selecao.processo_seletivo.exigencia_menos_protegida_que_dado_comprovado";

    private static readonly int PrimeiraOrdem = ConjuntoBasicoDaInscricao.Itens.Count;

    private readonly CascadingFixture _fixture;

    public ProtecaoDaExigenciaEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "Publicação recusa a exigência pessoal que comprova dado sensível e aceita a sensível")]
    public async Task Publicacao_ExigenciaMenosProtegidaQueODado_Recusa()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(Publicacao_ExigenciaMenosProtegidaQueODado_Recusa));
        Guid pessoal = await SemearTipoAsync(ClassificacaoDeProtecao.Pessoal, "ATESTADO_SIMPLES");
        Guid sensivel = await SemearTipoAsync(ClassificacaoDeProtecao.Sensivel, "LAUDO_MEDICO");

        await Aceito(ctx.PutExigenciaAsync(pessoal));
        await DeveRecusarAsync(ctx.PublicarAsync(), RecusaDeProtecao);

        await Aceito(ctx.PutExigenciaAsync(sensivel));
        await Aceito(ctx.PublicarAsync());
    }

    [Fact(DisplayName = "Tipo reclassificado para sensível entre a gravação e a publicação: a exigência publica sensível")]
    public async Task Publicacao_CongelaAProtecaoVigenteDoTipo()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(Publicacao_CongelaAProtecaoVigenteDoTipo));
        Guid tipo = await SemearTipoAsync(ClassificacaoDeProtecao.Pessoal, "ATESTADO_SIMPLES");
        await Aceito(ctx.PutExigenciaAsync(tipo));

        await ReclassificarAsync(tipo, ClassificacaoDeProtecao.Sensivel);
        await Aceito(ctx.PublicarAsync());

        using JsonDocument processo = JsonDocument.Parse(await ctx.ObterProcessoAsync());
        ClassificacaoPublicada(processo.RootElement.GetProperty("documentosExigidos").EnumerateArray().Single())
            .Should().Be("SENSIVEL");
    }

    [Fact(DisplayName = "Tipo reclassificado para pessoal entre a gravação e a publicação: a publicação recusa o dado sensível comprovado")]
    public async Task Publicacao_TipoReclassificadoParaMenosProtegido_Recusa()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(Publicacao_TipoReclassificadoParaMenosProtegido_Recusa));
        Guid tipo = await SemearTipoAsync(ClassificacaoDeProtecao.Sensivel, "LAUDO_MEDICO");
        await Aceito(ctx.PutExigenciaAsync(tipo));

        await ReclassificarAsync(tipo, ClassificacaoDeProtecao.Pessoal);

        await DeveRecusarAsync(ctx.PublicarAsync(), RecusaDeProtecao);
    }

    [Fact(DisplayName = "Exigência pessoal que comprova a renda per capita (derivada) e o tipo de deficiência é recusada pelo tipo de deficiência")]
    public async Task Publicacao_ComprovaDadoDerivadoEDadoSensivel_RecusaPeloSensivel()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(Publicacao_ComprovaDadoDerivadoEDadoSensivel_RecusaPeloSensivel));
        Guid pessoal = await SemearTipoAsync(ClassificacaoDeProtecao.Pessoal, "DECLARACAO_RENDA_E_SAUDE");

        await Aceito(ctx.PutExigenciaAsync(pessoal, comprova: ["RENDA_PER_CAPITA", DadoSensivel]));

        await DeveRecusarAsync(ctx.PublicarAsync(), RecusaDeProtecao);
    }

    [Fact(DisplayName = "O painel de conformidade marca pendente o mesmo caso que a publicação recusa")]
    public async Task Painel_MarcaPendenteOQueAPublicacaoRecusa()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(Painel_MarcaPendenteOQueAPublicacaoRecusa));
        Guid pessoal = await SemearTipoAsync(ClassificacaoDeProtecao.Pessoal, "DECLARACAO_RENDA_E_SAUDE");
        await Aceito(ctx.PutExigenciaAsync(pessoal, comprova: ["RENDA_PER_CAPITA", DadoSensivel]));

        await DeveRecusarAsync(ctx.PublicarAsync(), RecusaDeProtecao);
        using JsonDocument painel = JsonDocument.Parse(await ctx.ObterConformidadeAsync());
        painel.RootElement.GetProperty("itens").EnumerateArray()
            .Single(i => i.GetProperty("codigo").GetString() == "exigencia_menos_protegida_que_dado_comprovado")
            .GetProperty("ok").GetBoolean().Should().BeFalse();
    }

    [Fact(DisplayName = "Reclassificar o tipo de documento depois da gravação não muda a exigência publicada")]
    public async Task ReclassificarOTipo_NaoMudaAExigenciaPublicada()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(ReclassificarOTipo_NaoMudaAExigenciaPublicada));
        Guid sensivel = await SemearTipoAsync(ClassificacaoDeProtecao.Sensivel, "LAUDO_MEDICO");
        await Aceito(ctx.PutExigenciaAsync(sensivel));
        await Aceito(ctx.PublicarAsync());

        await ReclassificarAsync(sensivel, ClassificacaoDeProtecao.Pessoal);

        using JsonDocument processo = JsonDocument.Parse(await ctx.ObterProcessoAsync());
        JsonElement exigencia = processo.RootElement.GetProperty("documentosExigidos").EnumerateArray().Single();
        ClassificacaoPublicada(exigencia).Should().Be("SENSIVEL");
        exigencia.GetProperty("dadosComprovados").EnumerateArray().Select(static f => f.GetString()).Should().Equal(DadoSensivel);
    }

    [Fact(DisplayName = "A retificação do ato conserva a proteção sensível publicada, mesmo depois do rebaixamento no cadastro")]
    public async Task Retificacao_TipoReclassificado_ConservaAProtecaoPublicada()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(Retificacao_TipoReclassificado_ConservaAProtecaoPublicada));
        Guid tipo = await SemearTipoAsync(ClassificacaoDeProtecao.Sensivel, "LAUDO_MEDICO");
        await Aceito(ctx.PutExigenciaAsync(tipo));
        await Aceito(ctx.PublicarAsync());
        await ReclassificarAsync(tipo, ClassificacaoDeProtecao.Pessoal);

        await Aceito(ctx.RetificarAsync());

        using JsonDocument processo = JsonDocument.Parse(await ctx.ObterProcessoAsync());
        ClassificacaoPublicada(processo.RootElement.GetProperty("documentosExigidos").EnumerateArray().Single())
            .Should().Be("SENSIVEL");
        await ConferirProtecaoNasDuasVersoesAsync(ctx.ProcessoId);
    }

    private static string? ClassificacaoPublicada(JsonElement exigencia) =>
        exigencia.GetProperty("tipoDocumento").GetProperty("protecao").GetProperty("classificacao").GetString();

    private async Task ConferirProtecaoNasDuasVersoesAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<VersaoConfiguracao> versoes = await db.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).OrderBy(v => v.NumeroVersao).ToListAsync();

        versoes.Should().HaveCount(2);
        foreach (VersaoConfiguracao versao in versoes)
        {
            using JsonDocument envelope = JsonDocument.Parse(versao.ConfiguracaoCongelada);
            envelope.RootElement.GetProperty("documentosExigidos").GetProperty("exigencias").EnumerateArray().Single()
                .GetProperty("classificacaoProtecao").GetString().Should().Be("SENSIVEL");
        }
    }

    [Fact(DisplayName = "A publicação recusa o tipo e o dado que aguardam a aprovação da proteção com as duas causas, sem a chave field")]
    public async Task Publicacao_TipoEDadoComProtecaoPendente_RecusaComAsDuasCausasSemCampo()
    {
        Contexto ctx = await ProcessoComDadoSensivelAsync(nameof(Publicacao_TipoEDadoComProtecaoPendente_RecusaComAsDuasCausasSemCampo));
        Guid sensivel = await SemearTipoAsync(ClassificacaoDeProtecao.Sensivel, "LAUDO_MEDICO", "Laudo médico");
        await Aceito(ctx.PutExigenciaAsync(sensivel));
        await VoltarParaPendenteAsync(sensivel);
        try
        {
            ConferirAsDuasCausasDeProtecaoSemCampo(await RecusadaAsync(ctx.PublicarAsync()));
        }
        finally
        {
            await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AprovarCatalogoAsync();
        }
    }

    private static async Task<JsonDocument> RecusadaAsync(Task<HttpResponseMessage> chamada)
    {
        HttpResponseMessage resposta = await chamada;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        return JsonDocument.Parse(corpo);
    }

    private static void ConferirAsDuasCausasDeProtecaoSemCampo(JsonDocument problema)
    {
        using (problema)
        {
            JsonElement[] causas = [.. problema.RootElement.GetProperty("errors").EnumerateArray()];
            causas.Select(static c => c.GetProperty("code").GetString()).Should().Equal(
                "uniplus.selecao.processo_seletivo.tipo_documento_com_protecao_pendente",
                "uniplus.selecao.processo_seletivo.dado_com_protecao_pendente");
            string[] mensagens = [.. causas.Select(static c => c.GetProperty("message").GetString()!)];
            mensagens[0].Should().StartWith("O tipo de documento 'Laudo médico', exigido pelo processo, aguarda a aprovação do Representante do controlador");
            mensagens[1].Should().StartWith("O dado do candidato 'Quilombola', usado pelo processo, aguarda a aprovação do Representante do controlador");
            mensagens.Should().AllSatisfy(static m => m.Should().NotContain("LAUDO_MEDICO").And.NotContain(DadoSensivel));
            causas.Any(static c => c.TryGetProperty("field", out JsonElement _)).Should().BeFalse("a causa do cadastro não aponta campo do pedido");
            problema.RootElement.GetProperty("code").GetString().Should().Be(causas[0].GetProperty("code").GetString());
        }
    }

    private async Task VoltarParaPendenteAsync(Guid tipoId)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE configuracao.tipos_de_documento SET protecao_situacao = 'PENDENTE' WHERE id = {tipoId}");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE configuracao.dados_do_candidato SET protecao_situacao = 'PENDENTE' WHERE codigo = {DadoSensivel}");
    }

    private async Task<Guid> SemearTipoAsync(ClassificacaoDeProtecao classificacao, string prefixo, string? nome = null)
    {
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
            $"{prefixo}_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}", nome ?? prefixo, null, "SAUDE", ["PDF"], 10 * 1024 * 1024,
            classificacao, "Comprovação documental do candidato.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Add(tipo);
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();
        return tipo.Id;
    }

    private async Task ReclassificarAsync(Guid tipoId, ClassificacaoDeProtecao classificacao)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoDocumento tipo = await db.TiposDocumento.SingleAsync(t => t.Id == tipoId);
        tipo.Atualizar(new DeclaracaoDoTipoDocumento(
            tipo.Codigo.Valor, tipo.Nome, tipo.Descricao, tipo.Categoria, [.. tipo.FormatosAceitos.Select(static formato => formato.Codigo())], tipo.TamanhoMaximoBytes,
            classificacao, tipo.FinalidadeTratamento, tipo.HipoteseLegal)).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();
    }

    /// <summary>Um processo publicável cuja inscrição coleta um dado sensível do catálogo.</summary>
    private async Task<Contexto> ProcessoComDadoSensivelAsync(string nome)
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);

        Contexto ctx = await SemearContextoAsync(api, nome);
        (await ctx.PutItensAsync()).StatusCode.Should().Be(HttpStatusCode.NoContent);
        return ctx;
    }

    private static async Task<Contexto> SemearContextoAsync(CascadingApiFactory api, string nome)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder
            .SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"{nome} {Guid.CreateVersion7()}" });
        return new Contexto(api, api.CreateClient(), processo.Id, documento.Id, processo.CronogramaFases.Single().Id);
    }

    private static async Task<HttpResponseMessage> Aceito(Task<HttpResponseMessage> chamada)
    {
        HttpResponseMessage resposta = await chamada;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().BeOneOf([HttpStatusCode.NoContent, HttpStatusCode.Created], corpo);
        return resposta;
    }

    private static async Task DeveRecusarAsync(Task<HttpResponseMessage> chamada, string codigo)
    {
        HttpResponseMessage resposta = await chamada;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be(codigo, corpo);
        problema.RootElement.GetProperty("detail").GetString().Should().Contain(DadoSensivel);
    }

    private sealed record Contexto(CascadingApiFactory Api, HttpClient Client, Guid ProcessoId, Guid DocumentoEditalId, Guid FaseId)
    {
        public Task<HttpResponseMessage> PutItensAsync() =>
            EnviarAsync(
                HttpMethod.Put,
                new Uri($"/api/selecao/admin/processos-seletivos/{ProcessoId}/formularios/INSCRICAO/itens", UriKind.Relative),
                new { itens = new[] { ItemSensivel() } });

        private static object ItemSensivel() =>
            FormularioDeInscricaoHttp.Item(DadoSensivel, PrimeiraOrdem, DadoSensivel, "SIM_OU_NAO", "NUNCA", paginaCodigo: FormularioDeInscricaoHttp.Secao);

        public Task<HttpResponseMessage> PutExigenciaAsync(Guid tipoDocumentoId, string[]? comprova = null) =>
            EnviarAsync(
                HttpMethod.Put,
                new Uri($"/api/selecao/processos-seletivos/{ProcessoId}/documentos-exigidos", UriKind.Relative),
                new[] { new { forma = "DOCUMENTO", documento = DocumentoDaExigencia(tipoDocumentoId, comprova ?? [DadoSensivel]) } });

        private object DocumentoDaExigencia(Guid tipoDocumentoId, string[] dadosComprovados) => new
        {
            tipoDocumento = new { id = tipoDocumentoId },
            momento = new { faseId = FaseId, formularioCodigo = "INSCRICAO" },
            aplicabilidade = new { tipo = "GERAL", condicoes = Array.Empty<object>() },
            indeferimento = new { obrigatorio = false, basesLegais = Array.Empty<object>() },
            requisitos = RequisitosDoDocumentoDeTeste.QualquerFormatoEmJson,
            dadosComprovados,
        };

        public Task<HttpResponseMessage> PublicarAsync() =>
            EnviarAsync(HttpMethod.Post, Rota("publicacao"), CorpoDoAto(DocumentoEditalId, "EDITAL_ABERTURA", "001/2026"));

        public async Task<HttpResponseMessage> RetificarAsync()
        {
            Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(Api, ProcessoId);
            return await PublicacaoPeloEndpointDeTeste.RetificarAsync(Client, ProcessoId, documento);
        }

        public Task<string> ObterConformidadeAsync() => LerAsync(Rota("conformidade"));

        public Task<string> ObterProcessoAsync() => LerAsync(Rota(string.Empty));

        private async Task<string> LerAsync(Uri rota)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, rota);
            request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
            HttpResponseMessage resposta = await Client.SendAsync(request).ConfigureAwait(false);
            string corpo = await resposta.Content.ReadAsStringAsync().ConfigureAwait(false);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
            return corpo;
        }

        private Uri Rota(string recurso) => new($"/api/selecao/processos-seletivos/{ProcessoId}/{recurso}".TrimEnd('/'), UriKind.Relative);

        private static object CorpoDoAto(Guid documentoId, string tipoAto, string numero) => new
        {
            numero,
            documentoEditalId = documentoId,
            ato = new
            {
                orgao = "CEPS",
                serie = "EDITAL",
                ano = 2026,
                dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                assinante = "Diretor do CEPS",
                tipoAtoCodigo = tipoAto,
            },
        };

        private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, Uri rota, object corpo)
        {
            using HttpRequestMessage request = new(metodo, rota) { Content = JsonContent.Create(corpo) };
            request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
            return await Client.SendAsync(request).ConfigureAwait(false);
        }
    }
}
