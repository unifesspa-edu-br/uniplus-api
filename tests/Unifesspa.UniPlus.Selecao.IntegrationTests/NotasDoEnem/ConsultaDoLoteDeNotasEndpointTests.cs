namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.PessoaDaBancaDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>
/// A consulta ao lote de notas importado: a identificação mascarada de cada inscrito, da linha sem inscrito
/// e dos ausentes, sem CPF completo em nenhuma coluna, e o lote inexistente da edição.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ConsultaDoLoteDeNotasEndpointTests
{
    private readonly CascadingFixture _fixture;
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio;

    public ConsultaDoLoteDeNotasEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
        _apoio = new ApoioDaImportacaoDeNotasDeTeste(fixture);
    }

    [Fact]
    public Task Obter_SemPermissao_OcultaIdentificadores() => ConferirConsultaAsync(false);

    [Fact]
    public Task Obter_ComPermissao_ExibeIdentificadores() => ConferirConsultaAsync(true);

    private async Task ConferirConsultaAsync(bool permitido)
    {
        Cenario cenario = await _apoio.NovoCenarioAsync([0, 1, 2, 3, 4, 5], semSegundaOpcao: [4]);
        await _apoio.CancelarAposEnvioAsync(cenario, 5);
        using HttpClient cliente = _fixture.Factory.CreateClient();
        using HttpResponseMessage importado = await ImportarAsync(cliente, cenario, ArquivoDeTeste());
        importado.StatusCode.Should().Be(HttpStatusCode.Created, await importado.Content.ReadAsStringAsync());
        Guid loteId = await IdDoLoteAsync(importado);
        string? pessoa = permitido ? await PrepararPessoaAsync(_fixture, cenario, lotes: true, identificador: true) : null;
        int posicaoInicial = _fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados.Count;
        using HttpResponseMessage resposta = await ConsultarAsync(cliente, $"{cenario.Base}/{loteId}", pessoa);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        ConferirResposta(corpo, cenario, pessoa, permitido, posicaoInicial);
        await ConferirDadosGravadosAsync(loteId);
    }

    private void ConferirResposta(string corpo, Cenario cenario, string? pessoa, bool permitido, int posicaoInicial)
    {
        foreach (PersonasDeTeste.PessoaFicticia persona in Pessoas) corpo.Should().NotContain(persona.Cpf);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        ConferirDetalhe(documento.RootElement, cenario, permitido);
        ConferirRegistros(documento.RootElement, cenario, pessoa, permitido, posicaoInicial);
    }

    private static void ConferirDetalhe(JsonElement raiz, Cenario cenario, bool permitido)
    {
        ConferirOcorrencias(raiz, permitido);
        ConferirAusentes(raiz, cenario, permitido);
        if (!permitido) ConferirIdentificadoresOcultos(raiz);
    }

    private static void ConferirIdentificadoresOcultos(JsonElement raiz)
    {
        foreach (JsonElement elemento in raiz.GetProperty("ocorrencias").EnumerateArray().Concat(raiz.GetProperty("ausentes").EnumerateArray()))
        {
            foreach (string propriedade in new[] { "nomeDoCandidato", "cpfMascarado" })
                (elemento.TryGetProperty(propriedade, out JsonElement valor) && valor.ValueKind != JsonValueKind.Null).Should().BeFalse();
        }
    }

    private void ConferirRegistros(JsonElement raiz, Cenario cenario, string? pessoa, bool permitido, int posicaoInicial)
    {
        Guid[] inscricoes = InscricoesExibidas(raiz);
        inscricoes.Should().BeEquivalentTo(new[] { cenario.Inscricoes[0], cenario.Inscricoes[1], cenario.Inscricoes[4] });
        RegistroDecisaoAcesso[] registros = Registros(PermissaoSelecao.DadosIdentificadoresConsultar, posicaoInicial);
        if (permitido) registros.Select(r => r.AtorContaId).Should().OnlyContain(ator => ator == pessoa);
        else
        {
            registros.Where(r => r.InscricaoId is not null).Should().BeEmpty();
            registros = [.. Registros(PermissaoSelecao.LotesDoRetornoDoInepConsultar, posicaoInicial).Where(r => r.InscricaoId is not null)];
        }

        registros.Select(r => r.InscricaoId).Should().BeEquivalentTo(inscricoes.Select(id => (Guid?)id));
    }

    private static Guid[] InscricoesExibidas(JsonElement raiz) =>
        [.. raiz.GetProperty("ocorrencias").EnumerateArray()
            .Where(o => o.TryGetProperty("inscricaoId", out JsonElement id) && id.ValueKind == JsonValueKind.String)
            .Select(o => o.GetProperty("inscricaoId").GetGuid())
            .Concat(raiz.GetProperty("ausentes").EnumerateArray().Select(a => a.GetProperty("inscricaoId").GetGuid())).Distinct()];

    private RegistroDecisaoAcesso[] Registros(PermissaoSelecao permissao, int posicaoInicial) =>
        [.. _fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Skip(posicaoInicial).Where(r => r.Permissao == permissao.Codigo && r.Permitido)];

    private static byte[] ArquivoDeTeste() => Bytes(
    [
        LinhaComMatematicaAusente(Pessoas[0], 1), LinhaDeAusente(Pessoas[1], 2), Linha(Pessoas[2], 3),
        Linha(Pessoas[4], 4), Linha(Pessoas[4], 4, ["100", "722.2", "833.3", "544.4", "960"]), Linha(Pessoas[5], 6),
    ]);

    private static void ConferirOcorrencias(JsonElement raiz, bool permitido)
    {
        raiz.GetProperty("totalDeInscritosAtualizados").GetInt32().Should().Be(4);
        raiz.TryGetProperty("vigente", out _).Should().BeFalse();
        raiz.TryGetProperty("totalDeInscritosSemLinha", out _).Should().BeFalse();
        raiz.GetProperty("importadoPorNome").GetString().Should().Be("Test User");
        JsonElement[] ocorrencias = [.. raiz.GetProperty("ocorrencias").EnumerateArray()];
        ocorrencias.Should().NotContain(o => o.GetProperty("tipo").GetProperty("codigo").GetString() == "INSCRITO_SEM_LINHA");
        ConferirConflito(ocorrencias, permitido);
        ConferirLinhaSemInscrito(ocorrencias, permitido);
    }

    private static JsonElement Ocorrencia(JsonElement[] ocorrencias, string codigo) =>
        ocorrencias.Single(o => o.GetProperty("tipo").GetProperty("codigo").GetString() == codigo);

    private static void ConferirConflito(JsonElement[] ocorrencias, bool permitido)
    {
        JsonElement conflito = Ocorrencia(ocorrencias, "CONFLITO");
        if (permitido)
        {
            conflito.GetProperty("nomeDoCandidato").GetString().Should().Be(Pessoas[4].Nome);
            conflito.GetProperty("cpfMascarado").GetString().Should().Be(PessoaDaBancaDeTeste.CpfMascarado(Pessoas[4]));
        }
        OpcoesDe(conflito).Should().Equal("1:Medicina (Bacharelado) — Campus Universitário de Marabá — Marabá — Integral (Matutino e Vespertino)");
    }

    private static void ConferirLinhaSemInscrito(JsonElement[] ocorrencias, bool permitido)
    {
        JsonElement semInscrito = Ocorrencia(ocorrencias, "LINHA_SEM_INSCRITO");
        if (permitido)
        {
            semInscrito.GetProperty("cpfMascarado").GetString().Should().Be(PessoaDaBancaDeTeste.CpfMascarado(Pessoas[5]));
            semInscrito.GetProperty("nomeDoCandidato").GetString().Should().Be(Pessoas[5].Nome);
        }
        semInscrito.GetProperty("sexo").GetString().Should().Be(Pessoas[5].Sexo[..1]);
        semInscrito.GetProperty("ofertas").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static void ConferirAusentes(JsonElement raiz, Cenario cenario, bool permitido)
    {
        raiz.GetProperty("totalDeInscritosAusentes").GetInt32().Should().Be(2);
        JsonElement[] ausentes = [.. raiz.GetProperty("ausentes").EnumerateArray()];
        JsonElement parcial = ausentes.Single(a => a.GetProperty("inscricaoId").GetGuid() == cenario.Inscricoes[0]);
        if (permitido)
        {
            parcial.GetProperty("nomeDoCandidato").GetString().Should().Be(Pessoas[0].Nome);
            parcial.GetProperty("cpfMascarado").GetString().Should().Be(PessoaDaBancaDeTeste.CpfMascarado(Pessoas[0]));
        }
        parcial.GetProperty("areas").EnumerateArray().Select(a => a.GetString()).Should().Equal("MATEMATICA");
        OpcoesDe(parcial).Should().HaveCount(2);
        JsonElement total = ausentes.Single(a => a.GetProperty("inscricaoId").GetGuid() == cenario.Inscricoes[1]);
        total.GetProperty("areas").EnumerateArray().Select(a => a.GetString()).Should().HaveCount(5);
    }

    private async Task ConferirDadosGravadosAsync(Guid loteId)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string[] linhasGravadas = await db.Database.SqlQuery<string>($"""
            SELECT o::text AS "Value" FROM selecao.ocorrencias_da_importacao o WHERE o.importacao_id = {loteId}
            UNION ALL
            SELECT l::text AS "Value" FROM selecao.importacoes_de_notas_do_enem l WHERE l.id = {loteId}
            """).ToArrayAsync();
        linhasGravadas.Should().NotBeEmpty();
        foreach (string gravada in linhasGravadas)
        {
            gravada.Should().NotContain(Pessoas[5].Cpf).And.NotContain(Pessoas[4].Cpf);
        }
    }

    private static string[] OpcoesDe(JsonElement elemento) =>
        [.. elemento.GetProperty("ofertas").EnumerateArray()
            .Select(o => $"{o.GetProperty("ordem").GetInt32()}:{o.GetProperty("nome").GetString()}")];

    [Fact(DisplayName = "lote inexistente da edição é 404")]
    public async Task Obter_LoteInexistente_NaoEncontrado()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(HttpMethod.Get, $"{cenario.Base}/{Guid.CreateVersion7()}");

        HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.lote_nao_encontrado");
    }
}
