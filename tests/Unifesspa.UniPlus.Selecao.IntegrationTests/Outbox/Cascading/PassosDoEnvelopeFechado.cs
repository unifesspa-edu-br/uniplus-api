namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CatalogosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CheckpointsDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ItensDoChecklistDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PayloadsDoEnvelopeFechado;

internal static class PassosDoEnvelopeFechado
{
    /// <summary>O que um passo do ciclo lega aos seguintes: o contexto HTTP e as identidades que cada um descobriu.</summary>
    internal sealed class Cenario(CascadingApiFactory api, string sufixo, ContextoDoEnvelopeFechado ctx)
    {
        public CascadingApiFactory Api { get; } = api;

        public string Sufixo { get; } = sufixo;

        public ContextoDoEnvelopeFechado Ctx { get; set; } = ctx;

        public Guid ObjetivaId { get; set; }

        public Guid RedacaoId { get; set; }

        public Guid EntrevistaId { get; set; }

        public string ResolucaoPesoAreaEnem { get; set; } = string.Empty;

        public Guid AtoV1Id { get; set; }

        public string HashV1 { get; set; } = string.Empty;

        public Guid AtoV2Id { get; set; }

        public Guid VersaoV2Id { get; set; }

        public string HashV2 { get; set; } = string.Empty;
    }

    // Os últimos 8 hex de um GUID v7 (rand_b) são aleatórios — os PRIMEIROS 8 são o timestamp
    // em milissegundos, que só muda a cada ~65s e colidiria com LimpezaRegrasDistribuicaoMigrationTests
    // (mesma coleção sequencial, mesmo semeador) se os dois rodassem dentro da mesmo período.
    internal static async Task<Cenario> PrepararAsync(CascadingApiFactory api)
    {
        string sufixo = Guid.CreateVersion7().ToString("N")[^8..];

        await TiposDeAtoSeeder.SemearAsync(api.Services);
        await SemearTipoDeAtoResultadoPreliminarAsync(api);
        CatalogosSemeados catalogos = await SemearCatalogosRicosAsync(api, sufixo);

        return new Cenario(api, sufixo, new ContextoDoEnvelopeFechado(api, api.CreateClient(), catalogos));
    }

    internal static async Task ConfigurarTodasAsDimensoesAsync(Cenario c)
    {
        await CriarProcessoEmRascunhoAsync(c);
        await ExecutarPassoAsync(() => c.Ctx.PutProvaPresencialAsync(), HttpStatusCode.NoContent, "PUT prova presencial", "/prova-presencial");
        await DeclararEtapasAsync(c);
        await DeclararAtendimentoEVagasAsync(c);
        await DeclararFadaETaxaAsync(c);
        await DeclararDesempateEClassificacaoAsync(c);
        await DeclararFormularioAsync(c);
        await DeclararRegrasEDocumentosAsync(c);
    }

    internal static async Task PublicarEConfirmarV1Async(Cenario c)
    {
        await PublicarV1Async(c);
        await ConfirmarAtoV1Async(c);
    }

    internal static async Task ConferirIdentidadeEAtoV2Async(Cenario c)
    {
        await ConferirIdentidadeDasVersoesAsync(c);
        await ConfirmarAtoV2Async(c);
    }

    // Passo 1 — criar o processo em rascunho.
    internal static async Task CriarProcessoEmRascunhoAsync(Cenario c)
    {
        HttpResponseMessage criacao = await ExecutarPassoAsync(
            () => c.Ctx.CriarProcessoAsync($"PS Rico E2E {c.Sufixo}"),
            HttpStatusCode.Created, "criar processo", "POST /processos-seletivos");
        Guid processoId = await criacao.Content.ReadFromJsonAsync<Guid>();
        processoId.Should().NotBeEmpty();
        c.Ctx = c.Ctx with { ProcessoId = processoId };
    }

    // Passo 2 — cronograma e etapas (ordem de §4.2 do plano: etapas antes de tudo que as referencia).
    internal static async Task DeclararEtapasAsync(Cenario c)
    {
        await ExecutarPassoAsync(() => c.Ctx.PutCronogramaFasesAsync(), HttpStatusCode.NoContent, "PUT cronograma-fases", "/cronograma-fases");
        await EscolherOMotivoDaHomologacaoAsync(c);
        await ExecutarPassoAsync(() => c.Ctx.PutEtapasAsync(EtapasIniciais(c.Ctx.Catalogos.TipoBancaId)), HttpStatusCode.NoContent, "PUT etapas", "/etapas");

        ProcessoSeletivoDto processo = await c.Ctx.ObterProcessoAsync();
        c.ObjetivaId = processo.Etapas.Single(e => e.Identificacao.Nome == "Prova Objetiva").Id;
        c.RedacaoId = processo.Etapas.Single(e => e.Identificacao.Nome == "Redação").Id;
        await EscolherMotivosDaAnaliseDocumentalAsync(c);
        c.EntrevistaId = processo.Etapas.Single(e => e.Identificacao.Nome == "Entrevista").Id;
        processo.Etapas.Single(e => e.Id == c.ObjetivaId).Nota.Peso.Should().Be(
            3.5000m, "a Prova Objetiva nasce com este peso em EtapasIniciais — é o valor que o envelope das duas versões carrega");
    }

    private static async Task EscolherMotivosDaAnaliseDocumentalAsync(Cenario c)
    {
        Guid motivo = await MotivoDoCadastroDeTeste.SemearIdAsync(c.Api.Services);
        Guid fase = await LugaresDoProcessoDeTeste.FaseAsync(c.Api.Services, c.Ctx.ProcessoId, "RESULTADO_FINAL");
        await ExecutarPassoAsync(() => c.Ctx.PutMotivoNaFaseAsync(fase, motivo), HttpStatusCode.NoContent, "PUT motivo na fase", "/fases/{fase}/motivos-de-decisao/{motivo}");
        await ExecutarPassoAsync(() => c.Ctx.PutMotivoNaEtapaAsync(c.RedacaoId, motivo), HttpStatusCode.NoContent, "PUT motivo na etapa", "/etapas/{etapa}/motivos-de-decisao/{motivo}");
    }

    // A fase que homologa escolhe o motivo desfavorável da condição e um motivo favorável.
    private static async Task EscolherOMotivoDaHomologacaoAsync(Cenario c)
    {
        Guid motivoId = await MotivosDaHomologacaoSemeados.NoCadastroAsync(c.Api.Services, HomologacaoDasInscricoesDeTeste.MotivoSemResultadoNoInep);
        Guid faseId = await LugaresDoProcessoDeTeste.FaseAsync(c.Api.Services, c.Ctx.ProcessoId, "RESULTADO_FINAL");
        await ExecutarPassoAsync(() => c.Ctx.PutMotivoNaFaseAsync(faseId, motivoId), HttpStatusCode.NoContent, "PUT motivo na fase", "/fases/{fase}/motivos-de-decisao/{motivo}");
        Guid favoravelId = await MotivosDaHomologacaoSemeados.NoCadastroAsync(c.Api.Services, MotivosDaHomologacaoDeTeste.CodigoFavoravel);
        await ExecutarPassoAsync(() => c.Ctx.PutMotivoNaFaseAsync(faseId, favoravelId), HttpStatusCode.NoContent, "PUT motivo favorável na fase", "/fases/{fase}/motivos-de-decisao/{motivo}");
    }

    internal static async Task DeclararAtendimentoEVagasAsync(Cenario c)
    {
        Guid recursoId = await SemearRecursoAsync(c);
        await ExecutarPassoAsync(() => c.Ctx.PutAtendimentoEspecializadoAsync([], [recursoId], []), HttpStatusCode.NoContent, "PUT atendimento-especializado", "/atendimento-especializado");
        HttpResponseMessage resposta = await ExecutarPassoAsync(
            () => c.Ctx.PutDistribuicaoVagasAsync(), HttpStatusCode.OK, "PUT distribuicao-vagas", "/distribuicao-vagas");
        IReadOnlyList<ConfiguracaoDistribuicaoVagasDto> persistida =
            (await resposta.Content.ReadFromJsonAsync<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>>())!;
        persistida.Should().ContainSingle();
        persistida.Single().Quadro.Should().NotBeEmpty("o quadro é calculado pela Lei 12.711 na mesma operação que persiste (issue #848/#1283)");
        await ExecutarPassoAsync(() => c.Ctx.PutPreenchimentoDasVagasAsync(), HttpStatusCode.NoContent, "PUT preenchimento das vagas", "/preenchimento-das-vagas");
        await ExecutarPassoAsync(() => c.Ctx.PutOpcoesDeCursoAsync(), HttpStatusCode.NoContent, "PUT opcoes-de-curso", "/opcoes-de-curso");
    }

    private static async Task<Guid> SemearRecursoAsync(Cenario c)
    {
        await using AsyncServiceScope scope = c.Api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        RecursoAcessibilidade recurso = RecursoAcessibilidade.Criar($"LEDOR_{c.Sufixo}".ToUpperInvariant(), $"Ledor {c.Sufixo}", null).Value!;
        db.Add(recurso);
        await db.SaveChangesAsync();
        return recurso.Id;
    }

    // Passos 5 e 5b — FADA e taxa de inscrição: publicar sem declarar cobrança é
    // recusado, e o exemplo declara "não cobra".
    internal static async Task DeclararFadaETaxaAsync(Cenario c)
    {
        Guid baseLegalId = await SemearBaseLegalDoFadaAsync(c.Api);

        await ExecutarPassoAsync(() => c.Ctx.PutFadaAsync(baseLegalId), HttpStatusCode.NoContent, "PUT fada", "/fada");
        await ExecutarPassoAsync(() => c.Ctx.PutTaxaInscricaoAsync(), HttpStatusCode.NoContent, "PUT taxa-inscricao", "/taxa-inscricao");
    }

    // Passos 6, 7 e 7b — desempate e regras de eliminação referenciam a etapa Objetiva, já com Id real;
    // a classificação baseada em ENEM exige ao menos uma edição declarada para o dado EDICOES_DO_ENEM.
    internal static async Task DeclararDesempateEClassificacaoAsync(Cenario c)
    {
        await ExecutarPassoAsync(() => c.Ctx.PutReferenciaTemporalDadosAsync(), HttpStatusCode.NoContent, "PUT referencia-temporal-dados", "/referencia-temporal-dados");
        await ExecutarPassoAsync(() => c.Ctx.PutCriteriosDesempateAsync(c.ObjetivaId), HttpStatusCode.NoContent, "PUT criterios-desempate", "/criterios-desempate");
        c.ResolucaoPesoAreaEnem = await PesosAreaEnemSeeder.SemearResolucaoAsync(c.Api);

        await ExecutarPassoAsync(
            () => c.Ctx.PutClassificacaoAsync(c.ObjetivaId, c.ResolucaoPesoAreaEnem), HttpStatusCode.NoContent, "PUT classificacao", "/classificacao");
        await ExecutarPassoAsync(
            () => c.Ctx.PutOpcoesDoDadoAsync("EDICOES_DO_ENEM", [new { codigo = "2026", rotulo = "2026" }]),
            HttpStatusCode.NoContent, "PUT dados/EDICOES_DO_ENEM/opcoes", "/dados/EDICOES_DO_ENEM/opcoes");
    }

    // Passo 9 — formulário de inscrição, respondido na fase que coleta a inscrição, e os itens dele
    // (COR_RACA de seleção única; BAIXA_RENDA exibido quando COR_RACA=PRETA).
    internal static async Task DeclararFormularioAsync(Cenario c)
    {
        Guid faseDeInscricaoId = (await c.Ctx.ObterProcessoAsync()).CronogramaFases.Single(f => f.TipoFase.ColetaInscricao).Id;

        await ExecutarPassoAsync(
            () => c.Ctx.PutFormularioAsync("Formulário de Inscrição — PS Rico E2E", faseDeInscricaoId),
            HttpStatusCode.NoContent, "PUT formulario", "admin/processos-seletivos/{id}/formularios/INSCRICAO");
        await ExecutarPassoAsync(
            () => c.Ctx.PutDadosColetadosAsync(),
            HttpStatusCode.NoContent, "PUT itens do formulario", "admin/processos-seletivos/{id}/formularios/INSCRICAO/itens");
    }

    // Passos 10 a 13 — derivação (egresso de escola pública quando COR_RACA=PRETA), cascata de
    // remanejamento (matriz 8×7, uso de AC como alternativa: a cascata exige cobrir as 8 modalidades da distribuição),
    // documentos exigidos (vazio satisfaz vacuamente a base legal das exigências) e divulgação.
    internal static async Task DeclararRegrasEDocumentosAsync(Cenario c)
    {
        await ExecutarPassoAsync(() => c.Ctx.PutRegrasDerivacaoAsync(), HttpStatusCode.NoContent, "PUT regras-derivacao", "/regras-derivacao");
        await ExecutarPassoAsync(() => c.Ctx.PutDocumentosExigidosAsync([]), HttpStatusCode.NoContent, "PUT documentos-exigidos", "/documentos-exigidos");
        await ExecutarPassoAsync(
            () => c.Ctx.PutDivulgacaoAsync(["NUMERO_INSCRICAO", "NOME_ABREVIADO"], justificativa: null),
            HttpStatusCode.NoContent, "PUT divulgacao", "/divulgacao");
    }

    // Passo 14 — GET /conformidade: projeção HTTP do lista de conferência, não conferência independente. A publicação
    // do passo 15 só devolve 204 porque todos os gates já estão satisfeitos, então o exemplo rico
    // continua com todos os itens ok: a ampliação do lista de conferência não pode criar falso vermelho aqui.
    internal static async Task ConferirChecklistVerdeAsync(Cenario c)
    {
        HttpResponseMessage resposta = await ExecutarPassoAsync(() => c.Ctx.ObterConformidadeAsync(), HttpStatusCode.OK, "GET conformidade", "/conformidade");
        ConformidadeProcessoSeletivoDto conformidade = (await resposta.Content.ReadFromJsonAsync<ConformidadeProcessoSeletivoDto>())!;

        conformidade.ProcessoSeletivoId.Should().Be(
            c.Ctx.ProcessoId, "a coleção compartilha o Postgres com outros processos conformes — sem amarrar o ID, uma regressão no handler que ignorasse a rota devolveria a conformidade de outro processo");
        conformidade.Itens.Should().NotBeEmpty("uma lista vazia daria falso verde por AllSatisfy trivial");
        conformidade.Itens.Select(i => i.Codigo).Should().OnlyHaveUniqueItems("cada item do lista de conferência aparece uma única vez");
        conformidade.Itens.Should().OnlyContain(i => i.Ok, "o processo está completo — nenhum item deveria estar pendente");
        conformidade.Itens.Select(i => i.Codigo).Should().BeEquivalentTo(
            ItensEsperadosDoChecklist,
            "o conjunto exato de itens que este exemplo produz — remover um item do lista de conferência, ou acrescentar um item indevido marcado ok, muda este conjunto");
    }

    // Passo 15 — publicar. A publicação em si é 204; o ato ainda NÃO existe em Publicações neste
    // instante (fila durável) — é o que o passo seguinte confirma.
    internal static async Task PublicarV1Async(Cenario c)
    {
        Guid documentoV1 = await SemearDocumentoConfirmadoAsync(c.Api, c.Ctx.ProcessoId);

        await ExecutarPassoAsync(
            () => c.Ctx.PublicarAsync(documentoV1, numero: "042/2026", tipoAtoCodigo: "EDITAL_ABERTURA"),
            HttpStatusCode.NoContent, "POST publicacao", "/publicacao");
        c.AtoV1Id = await ObterAtoCriadorUnicoAsync(c.Api, c.Ctx.ProcessoId);
    }

    // Passo 16 — BARREIRA CAUSAL: confirmar o ato V1 registrado em Publicações antes de abrir a
    // sessão — "publicou" e "o ato existe" são afirmações diferentes. A identidade e o hash de V1,
    // gravados agora, são reconferidos no fechamento. O vínculo cross-módulo é provado pela
    // IDENTIDADE da versão que o ato guarda por valor, não pela existência dela.
    internal static async Task ConfirmarAtoV1Async(Cenario c)
    {
        AtoNormativo ato = await AtoNoRegistroCentral.LerAsync(c.Api, c.AtoV1Id);
        ato.TipoCodigo.Should().Be("EDITAL_ABERTURA");

        (string hashV1, Guid versaoV1Id) = await LerIdentidadeDaVersaoAsync(c.Api, c.AtoV1Id);
        c.HashV1 = hashV1;
        ato.VersaoDoObjeto.Should().NotBeNull("o ato guarda por valor a versão que ele governa (ADR-0075/0061)");
        ato.VersaoDoObjeto!.Id.Should().Be(versaoV1Id, "o ato de abertura governa exatamente V1");
        ato.VersaoDoObjeto.Hash.Should().Be(hashV1, "o hash guardado em Publicações é o mesmo que Seleção congelou para V1");
    }

    // Passo 17 — retificar pelo envio único: o ato retificador e o documento do edital da versão 2.
    internal static async Task RetificarPeloEnvioUnicoAsync(Cenario c)
    {
        Guid documentoV2 = await SemearDocumentoConfirmadoAsync(c.Api, c.Ctx.ProcessoId);

        await ExecutarPassoAsync(
            () => c.Ctx.RetificarAsync(documentoV2, "Correção do edital", numero: "042/2026-R", tipoAtoCodigo: "EDITAL_RETIFICACAO"),
            HttpStatusCode.NoContent, "POST retificacoes", "/retificacoes");
    }

    // Passo 18 — identidade das versões pelo AtoCriadorId: V2 retifica V1, nunca "qualquer ato do
    // processo". V1 permanece intacta (append-only).
    internal static async Task ConferirIdentidadeDasVersoesAsync(Cenario c)
    {
        (Guid atoV2Id, Guid atoV2RetificaId, string hashV1AposFechamento, Guid versaoV2Id, string hashV2) =
            await LerVersoesAposFechamentoAsync(c.Api, c.Ctx.ProcessoId);

        atoV2Id.Should().NotBe(c.AtoV1Id, "a retificação cria um ato novo — nunca reaproveita o de abertura");
        atoV2RetificaId.Should().Be(c.AtoV1Id, "V2.AtoCriadorRetificaId aponta para o ato que ela retifica: V1");
        hashV1AposFechamento.Should().Be(c.HashV1, "a versão anterior é imutável — a retificação não muta o passado (append-only)");
        c.AtoV2Id = atoV2Id;
        c.VersaoV2Id = versaoV2Id;
        c.HashV2 = hashV2;
    }

    // Passo 19 — confirmar o ato V2 em Publicações pela identidade EXATA de V2, não "qualquer ato do
    // processo": é a barreira que o plano nomeia como bloqueante.
    internal static async Task ConfirmarAtoV2Async(Cenario c)
    {
        AtoNormativo ato = await AtoNoRegistroCentral.LerAsync(c.Api, c.AtoV2Id);

        ato.AtoRetificadoId.Should().Be(c.AtoV1Id, "no ato registrado em Publicações, a relação de retificação espelha a de Seleção");
        ato.TipoCodigo.Should().Be("EDITAL_RETIFICACAO");
        ato.VersaoDoObjeto.Should().NotBeNull("o ato guarda por valor a versão que ele governa (ADR-0075/0061)");
        ato.VersaoDoObjeto!.Id.Should().Be(c.VersaoV2Id, "o ato retificador governa exatamente V2 — nunca V1 nem uma versão obsoleta");
        ato.VersaoDoObjeto.Hash.Should().Be(c.HashV2, "o hash guardado em Publicações é o mesmo que Seleção congelou para V2");
        c.HashV2.Should().NotBe(c.HashV1, "V2 congela outra configuração — se os hashes coincidissem, a asserção de identidade acima seria vácua");
    }

    // Passo 20 — GET /snapshot-vigente == versão 2. A retificação de ato único recongela a configuração
    // vigente: o peso dentro da configuração congelada, casado pelo id da etapa — nunca por posição no
    // array —, segue o da versão 1.
    internal static async Task ConferirSnapshotVigenteAsync(Cenario c)
    {
        HttpResponseMessage resposta = await ExecutarPassoAsync(() => c.Ctx.ObterSnapshotVigenteAsync(), HttpStatusCode.OK, "GET snapshot-vigente", "/snapshot-vigente");
        SnapshotVigenteDto snapshot = (await resposta.Content.ReadFromJsonAsync<SnapshotVigenteDto>())!;

        snapshot.AtoId.Should().Be(c.AtoV2Id, "o snapshot vigente aponta para o ato que o governa — V2, depois da retificação");
        LocalizarEtapaPorId(snapshot.Configuracao, c.ObjetivaId)["peso"]!.GetValue<string>().Should().Be(
            "3.5000", "V2 congela a configuração vigente — o peso da Prova Objetiva é o da versão 1");
        snapshot.HashConfiguracao.Should().NotBe(c.HashV1, "V2 é uma versão congelada distinta de V1: toda retificação acrescenta o bloco da retificação ao envelope");
        ConferirQuadroDePesosPorArea(snapshot.Configuracao["classificacao"]!, c.ResolucaoPesoAreaEnem);
        await ConferirQueSoHaDuasVersoesAsync(c);
    }

    // O quadro de pesos por área chega ao envelope publicado: a resolução declarada e um item por
    // grupo, ordenado pelo código do grupo.
    internal static void ConferirQuadroDePesosPorArea(JsonNode classificacao, string resolucaoPesoAreaEnem)
    {
        classificacao["resolucaoPesoAreaEnem"]!.GetValue<string>().Should().Be(resolucaoPesoAreaEnem);
        classificacao["escalaNotaFinal"]!.GetValue<string>().Should().Be("1000.0000");
        classificacao["quadroPesoAreaEnem"]!.AsArray()
            .Select(static grupo => grupo!["grupoAreaEnem"]!["codigo"]!.GetValue<string>())
            .Should().Equal("HUMANISTICA_I", "HUMANISTICA_II", "SAUDE_E_BIOLOGICAS", "TECNOLOGICA");
    }

    internal static async Task ConferirQueSoHaDuasVersoesAsync(Cenario c)
    {
        await using AsyncServiceScope scope = c.Api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int total = await db.VersoesConfiguracao.AsNoTracking().CountAsync(v => v.ProcessoSeletivoId == c.Ctx.ProcessoId);

        total.Should().Be(2, "publicação (V1) + retificação (V2) — nada mais congelou uma versão");
    }
}
