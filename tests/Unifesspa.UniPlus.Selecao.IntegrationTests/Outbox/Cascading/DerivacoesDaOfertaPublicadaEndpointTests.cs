namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class DerivacoesDaOfertaPublicadaEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Publicar_ImportacaoComCotaECondicaoNaoColetada_LeDerivacoesComOperadoresRotulados()
    {
        (Guid processo, _) = await PublicarAsync(citaOutroDado: true);
        using HttpClient cliente = fixture.Factory.CreateClient();
        JsonObject resposta = await LerAsync(cliente, processo);

        JsonArray derivacoes = resposta["derivacoesDaOferta"]!.AsArray();
        derivacoes.Select(static d => d!["codigoDado"]!.GetValue<string>()).Should()
            .Equal("EGRESSO_ESCOLA_PUBLICA", "MODALIDADE", "OPTOU_PELAS_COTAS_DA_LEI");
        JsonNode[] condicoes = [.. derivacoes.SelectMany(static d => d!["regras"]!.AsArray())
            .SelectMany(static r => r!["quando"]?.AsArray() ?? [])
            .SelectMany(static grupo => grupo!.AsArray()).Select(static c => c!)];
        condicoes.Should().NotBeEmpty();
        condicoes.Should().OnlyContain(static c => !string.IsNullOrWhiteSpace(c["operador"]!["codigo"]!.GetValue<string>())
            && !string.IsNullOrWhiteSpace(c["operador"]!["rotulo"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Retificar_ImportacaoComCotaECondicaoNaoColetada_LeAntesEDepois()
    {
        (Guid processo, _) = await PublicarAsync(citaOutroDado: true);
        using HttpClient cliente = fixture.Factory.CreateClient();
        JsonArray antes = DerivacoesComTresDados(await LerAsync(cliente, processo));
        await RetificarAsync(cliente, processo);
        JsonArray depois = (await LerAsync(cliente, processo))["derivacoesDaOferta"]!.AsArray();
        JsonNode.DeepEquals(depois, antes).Should().BeTrue();
    }

    [Fact]
    public async Task Retificar_VersaoAntigaSemMetadadosDaOferta_LeAntesEDepois()
    {
        (Guid processo, _) = await PublicarAsync(citaOutroDado: false);
        await RemoverMetadadosDaOfertaAsync(processo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        JsonArray antes = DerivacoesComTresDados(await LerAsync(cliente, processo));
        await RetificarAsync(cliente, processo);
        JsonArray depois = (await LerAsync(cliente, processo))["derivacoesDaOferta"]!.AsArray();
        JsonNode.DeepEquals(depois, antes).Should().BeTrue();
    }

    private static JsonArray DerivacoesComTresDados(JsonObject resposta)
    {
        JsonArray derivacoes = resposta["derivacoesDaOferta"]!.AsArray();
        derivacoes.Select(static d => d!["codigoDado"]!.GetValue<string>()).Should()
            .Equal("EGRESSO_ESCOLA_PUBLICA", "MODALIDADE", "OPTOU_PELAS_COTAS_DA_LEI");
        return derivacoes;
    }

    private async Task<(Guid Processo, Guid Documento)> PublicarAsync(bool citaOutroDado)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Dictionary<string, ReferenciaRegra> regras = await db.RolDeRegras.Where(r => r.Versao == "v1").ToDictionaryAsync(r => r.Codigo, r => r.Referencia());
        OpcoesDoProcessoSeletivoPublicavel opcoes = Opcoes(citaOutroDado, regras);
        FakeTimeProvider relogio = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, opcoes, relogio);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicarComPeriodoAsync(cliente, processo.Id, documento.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return (processo.Id, documento.Id);
    }

    private static OpcoesDoProcessoSeletivoPublicavel Opcoes(bool citaOutroDado, Dictionary<string, ReferenciaRegra> regras) => new()
    {
        Nome = $"Derivações da oferta {Guid.CreateVersion7()}",
        Origem = OrigemCandidatos.ImportacaoExterna,
        ComBancaDeImportacaoDeCandidatos = true,
        ComCicloDeRecurso = true,
        SemEtapas = true,
        Complementar = p => DefinirOferta(p, citaOutroDado, regras),
    };

    private static async Task<HttpResponseMessage> PublicarComPeriodoAsync(HttpClient cliente, Guid processo, Guid documento)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processo}/publicacao", UriKind.Relative));
        JsonObject corpo = JsonSerializer.SerializeToNode(ApoioDaPublicacaoDoProcessoSeletivo.NovoCorpoPublicacao(documento, "001/2026", InicioInscricao, FimInscricao))!.AsObject();
        corpo["ato"]!["dataDoAto"] = "2026-01-01";
        pedido.Content = JsonContent.Create(corpo);
        ApoioDaPublicacaoDoProcessoSeletivo.AppendTestAuth(pedido);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await cliente.SendAsync(pedido);
    }

    private static readonly DateTimeOffset InicioInscricao = new(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset FimInscricao = new(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3));

    private static void DefinirOferta(ProcessoSeletivo processo, bool citaOutroDado, Dictionary<string, ReferenciaRegra> regras)
    {
        List<(int, CondicaoDnf)> condicoes = [(0, CondicaoDnf.Criar("OPTOU_PELAS_COTAS_DA_LEI", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)];
        if (citaOutroDado)
        {
            condicoes.Add((0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PARDA")).Value!));
        }
        PredicadoDnf regra = PredicadoDnf.CriarDeCondicoesAgrupadas(condicoes).Value!;
        ConfiguracaoDistribuicaoVagas oferta = OfertaFederal(processo.DistribuicaoVagas.Single().OfertaCursoOrigemId, regra, regras);
        processo.DefinirDistribuicaoVagas([oferta], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        ConfiguracaoCascataRemanejamento cascata = ConfiguracaoCascataRemanejamento.Criar(regras[CriterioDeRemanejamento.OrdemDaLei12711.Codigo()], "AC",
            [.. ModalidadesFederaisLei12711.Codigos.SelectMany(static origem => ModalidadesFederaisLei12711.Codigos.Where(destino => destino != origem)
                .Select((destino, ordem) => DestinoRemanejamento.Criar(origem, ordem + 1, destino).Value!))]).Value!;
        processo.DefinirCascataRemanejamento(cascata).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo, substituir: true);
    }

    private static ConfiguracaoDistribuicaoVagas OfertaFederal(Guid id, PredicadoDnf regra, Dictionary<string, ReferenciaRegra> regras) =>
        ConfiguracaoDistribuicaoVagas.Criar(id, new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 80,
            PercentualDaReservaLegal = 0.5m,
            RegraDeDistribuicao = regras[RegraDeDistribuicaoDeVagas.Lei12711.Codigo()],
            RegraDeAjuste = regras["AJUSTE_VAGAS_ARTIGO_11_PARAGRAFO_UNICO"],
            ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(Guid.CreateVersion7(), "2022", 79m, 1.5m, 8.5m, "Censo 2022").Value!,
            Modalidades = [Modalidade("AC", true, regra), .. ModalidadesFederaisLei12711.Codigos.Select(c => Modalidade(c, false, regra))],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ModalidadeSelecionada Modalidade(string codigo, bool ampla, PredicadoDnf regra) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo,
            ampla ? NaturezaLegalModalidade.Ampla : NaturezaLegalModalidade.CotaReservada,
            ampla ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.DentroDaReservaLegal) with
        {
            RegraRemanejamento = ampla ? null : RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento,
            RegraDeAplicabilidade = ampla ? PredicadoDnf.SemClausula : regra,
            BaseLegal = "base legal",
        }).Value!;

    private static async Task<JsonObject> LerAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonNode.Parse(corpo)!.AsObject();
    }

    private async Task RetificarAsync(HttpClient cliente, Guid processo)
    {
        Guid documento = await SemearDocumentoAsync(processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento, new DateOnly(2026, 1, 1));
        corpo["periodoInscricaoInicio"] = JsonSerializer.SerializeToNode(InicioInscricao);
        corpo["periodoInscricaoFim"] = JsonSerializer.SerializeToNode(FimInscricao);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<Guid> SemearDocumentoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        FakeTimeProvider relogio = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processo, FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, relogio, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string('a', 64), relogio).IsSuccess.Should().BeTrue();
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        return documento.Id;
    }

    private async Task RemoverMetadadosDaOfertaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await db.VersoesConfiguracao.SingleAsync(v => v.ProcessoSeletivoId == processo);
        JsonObject envelope = JsonNode.Parse(versao.ConfiguracaoCongelada)!.AsObject();
        envelope["documentosExigidos"]!["definicoesDosDados"] = new JsonArray();
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(ContextoDosRotulos.SemContexto(envelope).AsObject());
        DocumentoCongelado congelado = new(bytes, versao.SchemaVersion, versao.AlgoritmoHash, versao.AtoCriadorHash);
        VersaoConfiguracao antiga = VersaoConfiguracao.Abrir(processo, congelado, versao.AtoCriadorId, versao.AtorUsuarioContaId, versao.VigenteAPartirDe);
        Result<EnvelopeReidratado> leitura = escopo.ServiceProvider.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(antiga);
        leitura.IsSuccess.Should().BeTrue(leitura.Error?.Message);
        await GravarEnvelopeAntigoAsync(db, versao.Id, antiga);
    }

    private const string ComandoDoEnvelopeAntigo =
        """
        UPDATE selecao.versoes_configuracao
        SET bytes_da_configuracao = {0},
            conteudo_da_configuracao = CAST({1} AS jsonb),
            hash_configuracao = {2}
        WHERE id = {3} AND numero_versao = 1
        """;

    private static async Task GravarEnvelopeAntigoAsync(UniPlusDbContext db, Guid id, VersaoConfiguracao antiga)
    {
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        int alteradas = await db.Database.ExecuteSqlRawAsync(
            ComandoDoEnvelopeAntigo,
            antiga.ConfiguracaoCongeladaCanonica,
            antiga.ConfiguracaoCongelada,
            antiga.HashConfiguracao,
            id);
        alteradas.Should().Be(1);
        await transacao.CommitAsync();
    }
}
