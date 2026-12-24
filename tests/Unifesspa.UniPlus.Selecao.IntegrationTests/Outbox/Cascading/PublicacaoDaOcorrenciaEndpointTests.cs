namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class PublicacaoDaOcorrenciaEndpointTests(CascadingFixture fixture)
{
    private const string Conta = "betina.neves";
    private const string NomeFicticio = "Fernanda Exemplo Uniplus";
    private const string EmailFicticio = "fernanda.exemplo@example.test";
    private const string Midia = "application/vnd.uniplus.publicacao-prevista-do-processo.v1+json";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_OcorrenciaExistente_DevolveOriginalECorrecao(bool porBanca)
    {
        Cenario cenario = await PrepararAsync(porBanca);
        await InserirInscricaoAsync(cenario.Processo.ProcessoId);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario.Processo, cenario.Chamada, cenario.Banca);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        ExigirOriginalECorrecao(corpo, cenario);
        corpo.Should().NotContain(NomeFicticio).And.NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain(EmailFicticio);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_OutroProcessoOuInexistente_MesmaRecusa(bool porBanca)
    {
        Cenario primeiro = await PrepararAsync(porBanca);
        Cenario outro = await PrepararAsync(porBanca);
        using HttpResponseMessage chamadaInexistente = await ConsultarAsync(primeiro.Processo, Guid.NewGuid(), primeiro.Banca);
        using HttpResponseMessage produtoInexistente = await ConsultarAsync(primeiro.Processo, primeiro.Chamada, primeiro.Banca, produtoId: Guid.NewGuid());
        await ConferirMesmaRecusaAsync(chamadaInexistente, produtoInexistente);
        if (porBanca)
        {
            using HttpResponseMessage bancaAlheia = await ConsultarAsync(primeiro.Processo, primeiro.Chamada, outro.Banca);
            await ConferirMesmaRecusaAsync(chamadaInexistente, bancaAlheia);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_ProcessoInexistente_MesmaRecusaDaPublicacaoInexistente(bool porBanca)
    {
        Cenario cenario = await PrepararAsync(porBanca);
        using HttpResponseMessage processo = await ConsultarAsync(cenario.Processo, cenario.Chamada, cenario.Banca, processoId: Guid.NewGuid());
        await ExigirPublicacaoNaoEncontradaAsync(processo);
    }

    private static async Task ConferirMesmaRecusaAsync(HttpResponseMessage esperada, HttpResponseMessage resposta)
    {
        esperada.StatusCode.Should().Be(HttpStatusCode.NotFound);
        resposta.StatusCode.Should().Be(esperada.StatusCode);
        using JsonDocument corpoEsperado = JsonDocument.Parse(await esperada.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        foreach (string campo in new[] { "status", "code", "type", "title" })
            corpo.RootElement.GetProperty(campo).ToString().Should().Be(corpoEsperado.RootElement.GetProperty(campo).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_SemConcessao_RecusaAntesDaLeitura(bool porBanca)
    {
        Cenario cenario = await PrepararAsync(porBanca);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario.Processo, cenario.Chamada, cenario.Banca, Conta, ciclo: 0);
        await ExigirPublicacaoNaoEncontradaAsync(resposta);
    }

    [Theory(DisplayName = "Quem só publica na unidade da fase do item lê a publicação dele")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_PelaUnidadeDaFase_DevolveAPublicacao(bool porBanca)
    {
        Cenario cenario = await PrepararAsync(porBanca);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, Conta, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar.Codigo);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario.Processo, cenario.Chamada, cenario.Banca, Conta);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        ExigirOriginalECorrecao(corpo, cenario);
    }

    private static void ExigirOriginalECorrecao(string corpo, Cenario cenario)
    {
        JsonElement[] atos = JsonDocument.Parse(corpo).RootElement.EnumerateArray().ToArray();
        atos.Select(static ato => ato.GetProperty("id").GetGuid()).Should().BeEquivalentTo([cenario.Original, cenario.Correcao]);
        atos.Single(ato => ato.GetProperty("id").GetGuid() == cenario.Correcao).GetProperty("atoCorrigidoId").GetGuid().Should().Be(cenario.Original);
    }

    private static Task ExigirPublicacaoNaoEncontradaAsync(HttpResponseMessage resposta) =>
        PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, "uniplus.selecao.ato_do_processo.nao_encontrado", HttpStatusCode.NotFound);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_ComInscricaoEnviada_RecusaAntesDaLeitura(bool porBanca)
    {
        Cenario cenario = await PrepararAsync(porBanca);
        await InscreverEConcederAsync(cenario.Processo.ProcessoId);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario.Processo, cenario.Chamada, cenario.Banca, Conta, ciclo: 0);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.auth.impedido_por_inscricao_no_processo");
    }

    private async Task<Cenario> PrepararAsync(bool porBanca)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(PublicacaoDaOcorrenciaEndpointTests));
        Guid documento = await processo.DocumentoDoItemAsync();
        IdentidadeDoItemDoEdital item = await processo.IdentidadeAsync(processo.Itens.PreliminarDaFase);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid versao = await banco.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processo.ProcessoId).Select(v => v.Id).SingleAsync();
        Guid chamada = await ChamadaDeTeste.PublicarAsync(banco, processo.ProcessoId, versao);
        Guid? banca = porBanca ? Guid.NewGuid() : null;
        if (banca is { } bancaId) await InserirBancaAsync(banco, processo.ProcessoId, bancaId);
        AtoDoProcesso original = CriarAto(processo.ProcessoId, documento, item, new(chamada, versao, banca), null);
        AtoDoProcesso correcao = CriarAto(processo.ProcessoId, documento, item, null, original.Id);
        await GravarAtosAsync(escopo.ServiceProvider, original, correcao);
        return new(processo, chamada, banca, original.Id, correcao.Id);
    }

    private static async Task GravarAtosAsync(IServiceProvider servicos, AtoDoProcesso original, AtoDoProcesso correcao)
    {
        IAtoDoProcessoRepository repositorio = servicos.GetRequiredService<IAtoDoProcessoRepository>();
        await repositorio.AdicionarAsync(original);
        await repositorio.AdicionarAsync(correcao);
        await servicos.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
    }

    private static AtoDoProcesso CriarAto(Guid processo, Guid documento, IdentidadeDoItemDoEdital item, ContextoDaPublicacao? contexto, Guid? corrigido) =>
        AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.NewGuid(), processo, item.AtoCodigo, "Resultado", "1/2027",
            new DateOnly(2027, 1, 20), "Responsável", "uni", "processo", documento, [],
            PublicacaoDoItem: contexto is null ? null : PublicacaoDoItemDoEdital.Original(item, 1, contexto: contexto),
            AtoCorrigidoId: corrigido, MotivoDaCorrecao: corrigido is null ? null : "Correção"), DateTimeOffset.UtcNow).Value!;

    private static async Task InserirBancaAsync(UniPlusDbContext banco, Guid processo, Guid banca)
    {
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await banco.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado) VALUES ({banca}, {processo}, 'banca', 'FASE', false)");
        await InserirDeclaracaoDaBancaAsync(banco, processo, banca);
        await transacao.CommitAsync();
    }

    private static async Task InserirDeclaracaoDaBancaAsync(UniPlusDbContext banco, Guid processo, Guid banca)
    {
        int declaracoes = await banco.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.bancas_requeridas
                (id, processo_seletivo_id, chave_local, fase_cronograma_id, posicao_no_tipo,
                 tipo_banca_origem_id, codigo, nome, papel, exige_duas_ou_mais_bancas,
                 encerra_recurso_na_primeira_instancia, tipos_de_decisao_julgados, created_at)
            SELECT {banca}, b.processo_seletivo_id, 'banca', b.fase_cronograma_id, b.posicao_no_tipo + 1,
                   b.tipo_banca_origem_id, b.codigo, b.nome, b.papel, b.exige_duas_ou_mais_bancas,
                   b.encerra_recurso_na_primeira_instancia, b.tipos_de_decisao_julgados, b.created_at
            FROM selecao.bancas_requeridas b
            JOIN selecao.fases_cronograma f ON f.id = b.fase_cronograma_id
            WHERE b.processo_seletivo_id = {processo} AND f.chave_local = {ProcessoComResultadosPreliminares.ChaveDaFase}
            ORDER BY b.id LIMIT 1
            """);
        declaracoes.Should().Be(1);
    }

    private static async Task<HttpResponseMessage> ConsultarAsync(ProcessoComResultadosPreliminares processo, Guid chamada, Guid? banca, string? conta = null, int ciclo = 1, Guid? produtoId = null, Guid? processoId = null)
    {
        string trechoBanca = banca is null ? "" : $"/bancas/{banca}";
        string rota = $"/api/selecao/processos-seletivos/{processoId ?? processo.ProcessoId}/produtos-previstos/{produtoId ?? processo.Itens.PreliminarDaFase}/chamadas/{chamada}{trechoBanca}/ciclos/{ciclo}/publicacao";
        using HttpRequestMessage pedido = PublicarAtoAvulsoEndpointTests.Autenticado(HttpMethod.Get, rota);
        pedido.Headers.TryAddWithoutValidation("Accept", Midia);
        if (conta is not null) { pedido.Headers.Remove(TestAuthHandler.UserIdHeader); pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta); }
        return await processo.Client.SendAsync(pedido);
    }

    private async Task InscreverEConcederAsync(Guid processo)
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid unidade = await banco.ProcessosSeletivos.Where(p => p.Id == processo).Select(p => p.UnidadeAdministradoraOrigemId).SingleAsync();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ProcessosAcompanhar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Conta, perfil, EscopoDaConcessao.DaUnidade(unidade));
        await InserirInscricaoAsync(processo);
    }

    private async Task InserirInscricaoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Inscricao inscricao = Inscricao.Reidratar(Guid.NewGuid(), processo,
            TitularDaInscricao.Reidratar(PersonasDeTeste.FernandaDrumond, Conta, TestAuthHandler.DefaultIssuer),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "000001", CancelamentoDaInscricao.Reidratar(null, null, null)),
            Formulario(), 1, new DatasDeGravacaoDaInscricao(default, null));
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
    }

    private static FormularioDaInscricao Formulario() => FormularioDaInscricao.Reidratar(Guid.NewGuid(),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor), ["NOME"] = JsonSerializer.SerializeToElement(NomeFicticio), ["EMAIL"] = JsonSerializer.SerializeToElement(EmailFicticio) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal) { ["CPF"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true), ["NOME"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false), ["EMAIL"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false) },
        FormulariosDoProcessoDeTeste.Produtores(["CPF", "NOME", "EMAIL"], []));

    private sealed record Cenario(ProcessoComResultadosPreliminares Processo, Guid Chamada, Guid? Banca, Guid Original, Guid Correcao);
}
