namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Cursos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.Cursos.ApoioDaOrdenacaoAlfabetica;

/// <summary>
/// Cada campo que a listagem de cursos publica para ordenação ordena de dado por ele, nos dois sentidos. Cada campo tem
/// um cenário próprio, com dois cursos cujo valor naquele campo põe o segundo antes do primeiro; um campo novo sem
/// cenário falha por não estar no dicionário.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class OrdenacaoPorCadaCampoDosCursosEndpointTests
{
    // O primeiro curso é criado antes e vem antes do segundo em todos os campos. Cada cenário inverte só o campo sob teste,
    // e o de criadoEm inverte todos os outros: nenhuma ordem coincide com a do campo testado.
    private static readonly DateTimeOffset PrimeiroInstante = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly CursoDoCenario Primeiro = new("Curso 1", "1", "Bacharelado", "Graduação");
    private static readonly CursoDoCenario Segundo = new("Curso 2", "2", "Licenciatura", "Pós-graduação");

    private static readonly Dictionary<string, Cenario> Cenarios = new(StringComparer.Ordinal)
    {
        [CamposOrdenacaoCurso.Nome] = new((x, y) => (x with { Nome = y.Nome }, y with { Nome = x.Nome }), SegundoVemAntes: true),
        [CamposOrdenacaoCurso.Codigo] = new((x, y) => (x with { Codigo = y.Codigo }, y with { Codigo = x.Codigo }), SegundoVemAntes: true),
        [CamposOrdenacaoCurso.Grau] = new((x, y) => (x with { Grau = y.Grau }, y with { Grau = x.Grau }), SegundoVemAntes: true),
        [CamposOrdenacaoCurso.NivelEnsino] = new((x, y) => (x with { NivelEnsino = y.NivelEnsino }, y with { NivelEnsino = x.NivelEnsino }), SegundoVemAntes: true),
        [CamposOrdenacaoCurso.CriadoEm] = new((x, y) => (y, x), SegundoVemAntes: false),
    };

    private readonly ConfiguracaoEndpointFixture _fixture;

    public OrdenacaoPorCadaCampoDosCursosEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    public static TheoryData<string> Campos { get; } = new(CamposOrdenacaoCurso.Todos);

    [Theory(DisplayName = "Ordenar por cada campo publicado põe os cursos na ordem do valor do campo, e o prefixo '-' a inverte")]
    [MemberData(nameof(Campos))]
    public async Task Listar_OrdenadoPorCadaCampo_SegueOValorDoCampo(string campo)
    {
        Cenario cenario = Cenarios[campo];
        string bloco = Bloco();
        using HttpClient client = _fixture.Factory.CreateClient();
        (string primeiro, string segundo) = await CriarOsDoisAsync(client, bloco, cenario);

        IReadOnlyList<string> crescente = await NomesAsync(client, bloco, campo);
        IReadOnlyList<string> decrescente = await NomesAsync(client, bloco, $"-{campo}");

        string[] esperada = cenario.SegundoVemAntes ? [segundo, primeiro] : [primeiro, segundo];
        crescente.Should().Equal(esperada);
        decrescente.Should().Equal(esperada.Reverse());
    }

    // O relógio do host grava o criadoEm: cada curso é criado num instante próprio, para a ordem de criação não depender de
    // duas gravações caírem em instantes diferentes.
    private async Task<(string Primeiro, string Segundo)> CriarOsDoisAsync(HttpClient client, string bloco, Cenario cenario)
    {
        RelogioDeTeste relogio = ((ConfiguracaoEndpointFactory)_fixture.Factory).Relogio;
        (CursoDoCenario doPrimeiro, CursoDoCenario doSegundo) = cenario.Trocar(Primeiro, Segundo);
        using IDisposable noPrimeiroInstante = relogio.CongelarEm(PrimeiroInstante);
        string primeiro = await CriarAsync(client, bloco, doPrimeiro);
        using IDisposable noSegundoInstante = relogio.CongelarEm(PrimeiroInstante.AddSeconds(1));
        return (primeiro, await CriarAsync(client, bloco, doSegundo));
    }

    private static async Task<string> CriarAsync(HttpClient client, string bloco, CursoDoCenario curso)
    {
        string nome = $"{bloco} {curso.Nome}";
        using HttpResponseMessage resposta = await PostAdminAsync(
            client, "/api/configuracao/admin/cursos", new { codigo = $"{bloco}_{curso.Codigo}", nome, grau = curso.Grau, nivelEnsino = curso.NivelEnsino });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return nome;
    }

    private static async Task<IReadOnlyList<string>> NomesAsync(HttpClient client, string bloco, string ordenacao)
    {
        using HttpResponseMessage resposta = await client.GetAsync(new Uri($"{Cursos}?q={bloco}%20&sort={ordenacao}&limit=100", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await LerNomesAsync(resposta);
    }

    private sealed record CursoDoCenario(string Nome, string Codigo, string Grau, string NivelEnsino);

    private sealed record Cenario(Func<CursoDoCenario, CursoDoCenario, (CursoDoCenario Primeiro, CursoDoCenario Segundo)> Trocar, bool SegundoVemAntes);
}
