namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

using CodigoDeContratoExtensions = Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions;

[Collection(CascadingCollection.Name)]
public sealed class CopiaDaListaNaBancaIncluidaPelaRetificacaoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Conta = "conta_ficticia_lista_retificacao";
    private const string Admin = "/api/configuracao/admin/listas-de-conferencia";
    private const string Fase = "fase_resultado_final";
    private const string Banca = "banca_lista_retificacao";

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);

    [Fact]
    public async Task Retificar_BancaNovaComListaCopiada_PersisteItensOrdemECondicoes()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        JsonArray itens = await CadastrarELerListaAsync(cenario);
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarComDadosDaInscricaoAsync();
        using (cliente)
        {
            await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(fixture.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            AcrescentarBanca(configuracao, itens);
            using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
            await ConferirBancoAsync(processo);
        }
    }

    private async Task<JsonArray> CadastrarELerListaAsync(CenarioDaPublicacaoDoRascunho cenario)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoConfiguracao.ListasDeConferenciaManter.Codigo, PermissaoConfiguracao.ListasDeConferenciaConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Conta, perfil, EscopoDaConcessao.DaInstituicao());
        JsonObject corpo = new() { ["codigo"] = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), ["nome"] = "Lista fictícia", ["itens"] = ItensDaLista() };
        using HttpResponseMessage criada = await EnviarAsync(cenario, HttpMethod.Post, Admin, corpo);
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        Guid id = await criada.Content.ReadFromJsonAsync<Guid>();
        using HttpResponseMessage leitura = await EnviarAsync(cenario, HttpMethod.Get, $"{Admin}/{id}");
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
        return (await leitura.Content.ReadFromJsonAsync<JsonNode>())!["itens"]!.AsArray();
    }

    private static JsonNode ItensDaLista() => JsonNode.Parse("""
        [{"chave":"documento","texto":"Conferir documento"},{"chave":"declaracao","texto":"Conferir declaração","condicoes":[[{"dado":"DESEJA_NOME_SOCIAL","operador":"IGUAL","valor":true}]]}]
        """)!;

    private static async Task<HttpResponseMessage> EnviarAsync(CenarioDaPublicacaoDoRascunho cenario, HttpMethod metodo, string rota, JsonNode? corpo = null)
    {
        using HttpClient cliente = cenario.HostProprio!.CreateClient();
        using HttpRequestMessage pedido = ClienteDoRascunhoDeTeste.Requisicao(Conta, metodo, rota, corpo?.ToJsonString(), chave: Guid.NewGuid().ToString());
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        return await cliente.SendAsync(pedido);
    }

    private async Task<(HttpClient, Guid, Guid)> PublicarComDadosDaInscricaoAsync()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar abertura) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db,
            OpcoesDaPublicacao(db));
        await EscolherMotivoDaAnaliseAsync(db, processo);
        HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicarAsync(cliente, processo.Id, abertura.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return (cliente, processo.Id, await SemearDocumentoConfirmadoAsync(fixture.Factory, processo.Id));
    }

    private static OpcoesDoProcessoSeletivoPublicavel OpcoesDaPublicacao(UniPlusDbContext db)
    {
        DateTimeOffset inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Processo fictício {Guid.NewGuid()}",
            ComDadosDaInscricao = true,
            OrdemDaFaseDeResultado = 2,
            InicioDaFaseDeResultado = inicio.AddDays(20),
            FimDasInscricoes = inicio.AddDays(21),
            FasesAdicionais = [FormularioDeTeste.FaseDeInscricao(1, inicio.AddDays(1), inicio.AddDays(10), comPublicacao: false)],
            Complementar = processo => DeclararAnaliseDocumental(processo, db),
        };
    }

    private static void DeclararAnaliseDocumental(ProcessoSeletivo processo, UniPlusDbContext db)
    {
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.Chave.Valor == Fase);
        OrigemDoTipoDeFase origem = new(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
            fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas)
        { Nome = fase.TipoFaseNome };
        RegraRecursoFase recurso = CriarRecurso(fase, db);
        PublicacoesDaFase publicacoes = HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa([.. fase.Produtos], recurso) with
        { TiposDeDecisao = ["HOMOLOGACAO_DAS_INSCRICOES", "ANALISE_DOCUMENTAL"] };
        FaseCronograma atualizada = FaseCronograma.Criar(fase.Chave, origem,
            new DecisoesDeCronogramaDaFase(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel), publicacoes, [BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DeRecursosDaFase()]).Value!;
        processo.DefinirCronogramaFases([.. processo.CronogramaFases.Where(f => f.Id != fase.Id), atualizada], [], new([])).IsSuccess.Should().BeTrue();
    }

    private static RegraRecursoFase CriarRecurso(FaseCronograma fase, UniPlusDbContext db)
    {
        ReferenciaRegra prazo = db.RolDeRegras.Single(r => r.Codigo == CodigoDeContratoExtensions.Codigo(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto) && r.Versao == "v1").Referencia();
        ReferenciaRegra procedimento = db.RolDeRegras.Single(r => r.Codigo == CodigoDeContratoExtensions.Codigo(RegraDeProcedimentoDoRecurso.Recorrecao) && r.Versao == "v1").Referencia();
        ReferenciaRegra conferencia = db.RolDeRegras.Single(r => r.Codigo == CodigoDeContratoExtensions.Codigo(RegraDeProcedimentoDoRecurso.Conferencia) && r.Versao == "v1").Referencia();
        Guid preliminar = fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
        return RegraRecursoFase.Criar(prazo, ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso }, preliminar,
            ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.HomologacaoDasInscricoes, null, procedimento), ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.AnaliseDocumental, null, conferencia)])).Value!;
    }

    private async Task EscolherMotivoDaAnaliseAsync(UniPlusDbContext db, ProcessoSeletivo processo)
    {
        string codigo = await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services);
        MotivoDeDecisao origem = (await db.MotivosDeDecisao.ToListAsync()).Single(m => m.Codigo.Valor == codigo);
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.Chave.Valor == Fase);
        MotivoDeDecisaoDoProcesso escolha = EscolhaDosMotivos.Incluir(new(processo, LugarDaDecisao.DaFase(fase.TipoFaseOrigemId), [], origem)).Value!;
        db.MotivosDeDecisaoDoProcesso.Add(escolha);
        await db.SaveChangesAsync();
    }

    private static void AcrescentarBanca(JsonObject documento, JsonArray itens)
    {
        JsonNode fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == Fase)!;
        fase.AsObject().ObterOuCriarLista("bancasRequeridas").Add(BancaDaFase(itens));
    }

    private static JsonObject BancaDaFase(JsonArray itens) => new()
    {
        ["chave"] = Banca,
        ["tipoBancaCodigo"] = "BANCA_ANALISE_DOCUMENTAL",
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
        ["itensDeConferencia"] = CondicoesNoDocumento.ParaItens(itens),
    };

    private async Task ConferirBancoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        FaseCronograma fase = (await db.FasesCronograma.AsNoTracking().Where(f => f.ProcessoSeletivoId == processo).ToListAsync()).Single(f => f.Chave.Valor == Fase);
        BancaRequerida banca = (await db.Set<BancaRequerida>().AsNoTracking().Where(b => b.FaseCronogramaId == fase.Id).ToListAsync()).Single(b => b.Chave.Valor == Banca);
        banca.Chave.Valor.Should().Be(Banca);
        (await EstadoDaRetificacaoNoBanco.VersoesAsync(fixture.Factory.Services, processo)).Should().HaveCount(2);
        ProcessoSeletivo raiz = await db.ProcessosSeletivos.AsNoTracking().Include(p => p.IdentidadesDasBancas)
            .ThenInclude(b => b.ItensDeConferencia).ThenInclude(i => i.Condicoes).AsSplitQuery().SingleAsync(p => p.Id == processo);
        ConferirItens(raiz.IdentidadesDasBancas.Single(b => b.Id == banca.Id));
    }

    private static void ConferirItens(IdentidadeDaBanca identidade)
    {
        ItemDeConferencia[] itens = [.. identidade.ItensDeConferencia.OrderBy(i => i.Posicao)];
        itens.Select(i => (i.Posicao, i.Chave.Valor, i.Texto, i.CondicoesDeclaradas)).Should().Equal(
            (1, "documento", "Conferir documento", false), (2, "declaracao", "Conferir declaração", true));
        itens[0].Condicoes.Should().BeEmpty();
        ComparacaoDoItemDeConferencia condicao = itens[1].Condicoes.Should().ContainSingle().Subject;
        (condicao.Alternativa, condicao.Posicao, condicao.CodigoDoDado, condicao.Operador, condicao.ValorBooleano)
            .Should().Be((1, 1, "DESEJA_NOME_SOCIAL", Operador.Igual, true));
    }
}
