namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class ConsultaDeConflitosDoRetornoEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_ConflitoReal_ProtegeIdentificadorEApresentaIndicacoes(bool identificador)
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid lote = await ImportarConflitoAsync(cliente, cenario);
        string pessoa = await PrepararPessoaAsync(cenario, lotes: true, identificador);
        using HttpResponseMessage lista = await ConsultarAsync(cliente, Rota(cenario), pessoa);
        using JsonDocument documento = await LerComSucessoAsync(lista);
        JsonElement conflito = documento.RootElement.EnumerateArray().Single();
        ConferirConflito(conflito, cenario, identificador);
        conflito.GetProperty("loteId").GetGuid().Should().Be(lote);
        conflito.GetProperty("situacao").GetProperty("editavel").GetBoolean().Should().BeTrue();
        using HttpResponseMessage detalhe = await ConsultarAsync(cliente, $"{Rota(cenario)}/{conflito.GetProperty("ocorrenciaId").GetGuid()}", pessoa);
        using JsonDocument documentoDoDetalhe = await LerComSucessoAsync(detalhe);
        ConferirConflito(documentoDoDetalhe.RootElement, cenario, identificador);
        ConferirRegistros(pessoa, conflito.GetProperty("candidato").GetProperty("inscricaoId").GetGuid(), identificador);
    }

    [Fact]
    public async Task Consultar_FaseEncerrada_RetornaListaEDetalhe()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await ImportarConflitoAsync(cliente, cenario);
        await EncerrarFaseAsync(cenario);
        using HttpResponseMessage lista = await ConsultarAsync(cliente, Rota(cenario), pessoa: null);
        using JsonDocument documento = await LerComSucessoAsync(lista);
        Guid ocorrencia = documento.RootElement.EnumerateArray().Single().GetProperty("ocorrenciaId").GetGuid();
        using HttpResponseMessage detalhe = await ConsultarAsync(cliente, $"{Rota(cenario)}/{ocorrencia}", pessoa: null);
        detalhe.StatusCode.Should().Be(HttpStatusCode.OK, await detalhe.Content.ReadAsStringAsync());
    }

    private void ConferirRegistros(string pessoa, Guid inscricaoId, bool identificador)
    {
        int quantidade = fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados.Count(r =>
            r.AtorContaId == pessoa && r.InscricaoId == inscricaoId &&
            r.Permissao == PermissaoSelecao.DadosIdentificadoresConsultar.Codigo && r.Permitido);
        quantidade.Should().Be(identificador ? 2 : 0);
    }

    private async Task EncerrarFaseAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(-2);
        DateTimeOffset fim = DateTimeOffset.UtcNow.AddDays(-1);
        const string codigoDaFase = "IMPORTACAO_NOTAS_INEP";
        int alteradas = await banco.Database.ExecuteSqlAsync($"UPDATE selecao.fases_cronograma SET inicio = {inicio}, fim = {fim} WHERE processo_seletivo_id = {cenario.Processo.ProcessoId} AND codigo = {codigoDaFase}");
        alteradas.Should().Be(1);
    }

    [Fact]
    public async Task Consultar_SemPermissaoDeLotes_RecusaListaEDetalhe()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await ImportarConflitoAsync(cliente, cenario);
        string pessoa = await PrepararPessoaAsync(cenario, lotes: false, identificador: true);
        using HttpResponseMessage lista = await ConsultarAsync(cliente, Rota(cenario), pessoa);
        using HttpResponseMessage detalhe = await ConsultarAsync(cliente, $"{Rota(cenario)}/{Guid.CreateVersion7()}", pessoa);
        lista.StatusCode.Should().Be(HttpStatusCode.NotFound);
        detalhe.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Obter_ConflitoDeOutraEdicao_RetornaNaoEncontrado()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await ImportarConflitoAsync(cliente, cenario);
        using HttpResponseMessage lista = await ConsultarAsync(cliente, Rota(cenario), pessoa: null);
        using JsonDocument documento = await LerComSucessoAsync(lista);
        Guid ocorrencia = documento.RootElement.EnumerateArray().Single().GetProperty("ocorrenciaId").GetGuid();
        string outraEdicao = Rota(cenario).Replace("/2025/", "/2026/", StringComparison.Ordinal);
        using HttpResponseMessage resposta = await ConsultarAsync(cliente, $"{outraEdicao}/{ocorrencia}", pessoa: null);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.conflito_nao_encontrado");
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    private static async Task<Guid> ImportarConflitoAsync(HttpClient cliente, Cenario cenario)
    {
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]);
        using HttpResponseMessage resposta = await ImportarAsync(cliente, cenario, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return await IdDoLoteAsync(resposta);
    }

    private async Task<string> PrepararPessoaAsync(Cenario cenario, bool lotes, bool identificador)
    {
        string pessoa = $"consulta.conflitos.{Guid.NewGuid():N}";
        List<string> permissoes = [PermissaoSelecao.DadosPublicosConsultar.Codigo, PermissaoSelecao.DadosInternosConsultar.Codigo];
        if (lotes) permissoes.Add(PermissaoSelecao.LotesDoRetornoDoInepConsultar.Codigo);
        if (identificador) permissoes.Add(PermissaoSelecao.DadosIdentificadoresConsultar.Codigo);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [.. permissoes]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        await DesignarAsync(fixture, cenario.Processo.ProcessoId, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa), FuncaoNaBanca.Integrante);
        return pessoa;
    }

    private static void ConferirConflito(JsonElement conflito, Cenario cenario, bool identificador)
    {
        conflito.GetRawText().Should().NotContain(NumeroDeInscricao(1));
        ConferirCandidato(conflito.GetProperty("candidato"), identificador);
        JsonElement[] linhas = [.. conflito.GetProperty("linhas").EnumerateArray()];
        linhas.Should().HaveCount(2);
        foreach (JsonElement linha in linhas) ConferirLinha(linha, identificador);
        JsonElement[] cursos = [.. conflito.GetProperty("cursos").EnumerateArray()];
        cursos.Should().HaveCount(2);
        cursos[0].GetProperty("oferta").GetProperty("ordem").GetInt32().Should().Be(1);
        ConferirCurso(cursos.Single(c => c.GetProperty("oferta").GetProperty("id").GetGuid() == cenario.Processo.OfertaTecnologicaId), 740.24m);
        ConferirCurso(cursos.Single(c => c.GetProperty("oferta").GetProperty("id").GetGuid() == cenario.Processo.OfertaHumanisticaId), 757.96m);
    }

    private static void ConferirCandidato(JsonElement candidato, bool identificador)
    {
        candidato.TryGetProperty("nome", out JsonElement nome).Should().Be(identificador);
        candidato.TryGetProperty("cpfMascarado", out JsonElement cpf).Should().Be(identificador);
        if (!identificador) return;
        nome.GetString().Should().NotBeNullOrWhiteSpace();
        cpf.GetString().Should().NotBeNullOrWhiteSpace();
    }

    private static void ConferirLinha(JsonElement linha, bool identificador)
    {
        linha.TryGetProperty("numeroDeInscricaoNoEnemMascarado", out JsonElement numero).Should().Be(identificador);
        if (identificador) numero.GetString().Should().Be(ItensDaInscricao.MascaraTotal);
        linha.GetProperty("mesmoNumeroDoEnemQue").GetArrayLength().Should().Be(1);
        linha.GetProperty("notas").GetArrayLength().Should().Be(5);
    }

    private static void ConferirCurso(JsonElement curso, decimal valorDaPrimeiraLinha)
    {
        JsonElement[] valores = [.. curso.GetProperty("valoresDasLinhas").EnumerateArray()];
        valores.Select(valor => valor.GetProperty("numeroDaLinha").GetInt32()).Should().BeEquivalentTo([1, 2]);
        valores.Single(valor => valor.GetProperty("numeroDaLinha").GetInt32() == 1).GetProperty("valorNaPrecisao").GetDecimal().Should().Be(valorDaPrimeiraLinha);
        valores.Single(valor => valor.GetProperty("numeroDaLinha").GetInt32() == 2).GetProperty("valorNaPrecisao").GetDecimal().Should().Be(700m);
        curso.GetProperty("linhaIndicada").GetInt32().Should().Be(1);
        curso.GetProperty("motivo").GetProperty("codigo").GetString().Should().Be("MAIOR_NOTA");
    }

    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);

    private static async Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, string rota, string? pessoa)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, rota, papel: pessoa is null ? "plataforma-admin" : null);
        if (pessoa is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, pessoa);
        }
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonDocument> LerComSucessoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        resposta.Headers.CacheControl.Should().NotBeNull();
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        return JsonDocument.Parse(corpo);
    }
}
