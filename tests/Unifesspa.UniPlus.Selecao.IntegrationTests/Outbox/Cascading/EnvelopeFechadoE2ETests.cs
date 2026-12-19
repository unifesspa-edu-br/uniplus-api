namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CatalogosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CheckpointsDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ItensDoChecklistDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PayloadsDoEnvelopeFechado;

/// <summary>
/// A cadeia completa do envelope fechado: um processo RICO,
/// publicado pelo caminho HTTP com todas as dimensões do envelope, o ato confirmado em Publicações — não só enfileirado —, a retificação pelo envio
/// único, o segundo ato confirmado retificando o primeiro, e a versão vigente refletindo a
/// retificação.
/// </summary>
/// <remarks>
/// <para>
/// Nenhum cenário isolado aqui é novo: cada elo já tem dono
/// (<c>RegistroDeAtoPorFilaDuravelTests</c>, <c>CicloDaRetificacaoEndpointTests</c>,
/// <c>EnvelopeCodecRoundTripTests</c>, <c>PoliticaDeOrdenacaoTests</c>). O que não existia em teste
/// algum era a <b>corrente inteira</b>, pelo caminho HTTP, com um processo que exercita dados
/// coletados, cascata de remanejamento, divulgação e formulário — o exemplo rico só era exercitado
/// por chamada direta ao domínio (<c>ExemploDeProcessoSeletivo</c>), nunca publicado por HTTP.
/// </para>
/// <para>
/// A golden fixture de <c>ExemploDeProcessoSeletivo</c> <b>não é oráculo</b> deste teste: a API de cronograma
/// resolve <c>TipoFaseId</c>/<c>TiposBancaIds</c> contra o catálogo vivo de Configuração, e o
/// envelope produzido por HTTP é semanticamente equivalente ao do exemplo de domínio, não idêntico
/// byte a byte. Os catálogos que os handlers resolvem (tipos de fase, tipos de banca, ofertas de
/// curso, referência de reserva demográfica, unidade administradora) não têm <c>HasData</c> — são
/// semeados aqui, diretamente pelo <c>DbContext</c> de cada módulo, sob o mesmo Postgres
/// compartilhado que a <see cref="CascadingFixture"/> já provisiona para o host inteiro. Falta de
/// seed de catálogo é falha de arranjo, nunca evidência de endpoint ausente.
/// </para>
/// </remarks>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class EnvelopeFechadoE2ETests
{
    private const string TituloDoCiclo =
        "Ciclo completo pelo HTTP: criar → configurar todas as dimensões → GET /conformidade verde → " +
        "publicar (ato V1 confirmado em Publicações) → abrir/alterar/fechar retificação (ato V2 confirmado, " +
        "retificando V1) → GET /snapshot-vigente reflete V2, V1 permanece intacta";

    private readonly CascadingFixture _fixture;

    public EnvelopeFechadoE2ETests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = TituloDoCiclo)]
    public async Task CicloCompleto_DoHttpAoAtoConfirmadoEmPublicacoes()
    {
        Cenario cenario = await PrepararAsync(_fixture.Factory);

        await ConfigurarTodasAsDimensoesAsync(cenario);
        await DeclararRecursoDoResultadoAsync(cenario);
        await ConferirChecklistVerdeAsync(cenario);
        await PublicarEConfirmarV1Async(cenario);
        await RetificarPeloEnvioUnicoAsync(cenario);
        await ConferirIdentidadeEAtoV2Async(cenario);
        await ConferirSnapshotVigenteAsync(cenario);
    }

    private static async Task DeclararRecursoDoResultadoAsync(Cenario cenario)
    {
        await PrepararCalendarioAsync(cenario);
        await DeclararFormularioDoRecursoAsync(cenario);
        JsonArray fases = JsonSerializer.SerializeToNode(CronogramaDeFases(cenario.Ctx.Catalogos))!.AsArray();
        fases[1]!["regraRecurso"] = RegraDoResultado();
        fases[1]!["bancasRequeridas"]!.AsArray().Add(JsonSerializer.SerializeToNode(BancaDoTipo(await TipoDaBancaDeRecursosAsync(cenario), todasModalidades: true)));
        await ExecutarPassoAsync(() => cenario.Ctx.EnviarAsync(HttpMethod.Put, $"{ContextoDoEnvelopeFechado.Rota}/{cenario.Ctx.ProcessoId}/cronograma-fases", fases), HttpStatusCode.NoContent, "PUT cronograma", "/cronograma-fases");
        await ExecutarPassoAsync(() => cenario.Ctx.EnviarAsync(HttpMethod.Put, $"{ContextoDoEnvelopeFechado.Rota}/{cenario.Ctx.ProcessoId}/algoritmo-contagem-prazo", new { codigo = ConvencaoDeContagemDoPrazo.AvancaDataUtil.Codigo(), versao = "v1" }), HttpStatusCode.NoContent, "PUT contagem de prazo", "/algoritmo-contagem-prazo");
    }

    private static JsonObject RegraDoResultado()
    {
        JsonObject regra = RegraDeRecursoAncoradaNoResultado();
        regra["formularioCodigo"] = "RECURSO_RESULTADO";
        regra["admiteInstanciaSuperior"] = false;
        regra.Remove("prazoSegundaInstanciaValor");
        regra.Remove("prazoSegundaInstanciaUnidade");
        regra["procedimentos"] = ProcedimentosDoResultado();
        return regra;
    }

    private static JsonArray ProcedimentosDoResultado() => new(
        Procedimento("HOMOLOGACAO_DAS_INSCRICOES"), Procedimento("ANALISE_DOCUMENTAL"));

    private static JsonObject Procedimento(string tipo) => new()
    {
        ["tipoDeDecisao"] = tipo,
        ["regraCodigo"] = "PROCEDIMENTO_RECURSO_RECORRECAO",
        ["regraVersao"] = "v1",
    };

    private static async Task PrepararCalendarioAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = cenario.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await ProcessoSeletivoPublicavelSeeder.GarantirCalendarioVigenteDoRecursoAsync(banco, new() { Nome = "Processo de teste", ComCicloDeRecurso = true });
    }

    private static async Task DeclararFormularioDoRecursoAsync(Cenario cenario)
    {
        Guid fase = (await cenario.Ctx.ObterProcessoAsync()).CronogramaFases.Single(f => f.TipoFase.OrigemId == cenario.Ctx.Catalogos.FaseDeResultadoId).Id;
        object formulario = new
        {
            faseId = fase,
            titulo = "Recurso",
            obrigatorio = false,
            paginas = new object[]
        {
            new { codigo = "DADOS", ordem = 0, tipo = "SECAO", bloco = (string?)null, apresentacao = new { titulo = "Dados" } },
            new { codigo = "REVISAO", ordem = 1, tipo = "BLOCO", bloco = "REVISAO_E_ACEITE", apresentacao = new { titulo = "Revisão e aceite" } },
        }
        };
        await ExecutarPassoAsync(() => cenario.Ctx.EnviarAsync(HttpMethod.Put, $"/api/selecao/admin/processos-seletivos/{cenario.Ctx.ProcessoId}/formularios/RECURSO_RESULTADO", formulario), HttpStatusCode.NoContent, "PUT formulário de recurso", "/formularios/RECURSO_RESULTADO");
    }

    private static async Task<Guid> TipoDaBancaDeRecursosAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = cenario.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoBanca? tipo = await banco.TiposBanca.SingleOrDefaultAsync(b => b.Codigo == TipoDeBanca.AnaliseDeRecursos);
        if (tipo is not null) { return tipo.Id; }
        tipo = TipoBanca.Criar(TipoDeBanca.AnaliseDeRecursos.Codigo(), new DeclaracaoDoTipoDeBanca(
            "Banca de recursos", "RESULTADO_FINAL", Papel: PapelDaBanca.JulgaAPrimeiraInstancia.Codigo(), ExigeDuasOuMaisBancas: false, EncerraRecursoNaPrimeiraInstancia: false, TiposDeDecisaoJulgados: [])).Value!;
        banco.TiposBanca.Add(tipo);
        await banco.SaveChangesAsync();
        return tipo.Id;
    }
}
