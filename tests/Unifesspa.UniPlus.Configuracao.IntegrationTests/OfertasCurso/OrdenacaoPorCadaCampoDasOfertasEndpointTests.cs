namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Cursos;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cada campo que a listagem de ofertas publica para ordenação ordena de dado por ele, nos dois sentidos. Cada campo tem
/// um cenário próprio, com duas ofertas cujo valor naquele campo põe a segunda antes da primeira; um campo novo sem
/// cenário falha por não estar no dicionário.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class OrdenacaoPorCadaCampoDasOfertasEndpointTests
{
    private static readonly DateTimeOffset InstanteDoLocal = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);

    // A primeira oferta é criada antes e vem antes da segunda em todos os campos. Cada cenário inverte só o campo sob teste,
    // e o de criadoEm inverte todos os outros: nenhuma ordem coincide com a do campo testado.
    private static readonly OfertaDoCenario Primeira = new("Curso 1", "1", "FACOM", "PARFOR", "EAD", "ALTERNANCIA_PEDAGOGICA", "INTEGRAL");
    private static readonly OfertaDoCenario Segunda = new("Curso 2", "2", "ICH", "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR");

    private static readonly Dictionary<string, Cenario> Cenarios = new(StringComparer.Ordinal)
    {
        [CamposOrdenacaoOfertaCurso.CursoNome] = new((x, y) => (x with { CursoNome = y.CursoNome }, y with { CursoNome = x.CursoNome }), SegundaVemAntes: true),
        [CamposOrdenacaoOfertaCurso.CursoCodigo] = new((x, y) => (x with { CursoCodigo = y.CursoCodigo }, y with { CursoCodigo = x.CursoCodigo }), SegundaVemAntes: true),
        [CamposOrdenacaoOfertaCurso.UnidadeOfertanteSigla] = new((x, y) => (x with { Sigla = y.Sigla }, y with { Sigla = x.Sigla }), SegundaVemAntes: true),
        [CamposOrdenacaoOfertaCurso.ProgramaDeOferta] = new((x, y) => (x with { Programa = y.Programa }, y with { Programa = x.Programa }), SegundaVemAntes: true),
        [CamposOrdenacaoOfertaCurso.FormatoPedagogico] = new((x, y) => (x with { Formato = y.Formato }, y with { Formato = x.Formato }), SegundaVemAntes: true),
        [CamposOrdenacaoOfertaCurso.RegimeDeFuncionamento] = new((x, y) => (x with { Funcionamento = y.Funcionamento }, y with { Funcionamento = x.Funcionamento }), SegundaVemAntes: true),
        [CamposOrdenacaoOfertaCurso.RegimeDeTurno] = new((x, y) => (x with { RegimeDeTurno = y.RegimeDeTurno }, y with { RegimeDeTurno = x.RegimeDeTurno }), SegundaVemAntes: true),
        [CamposOrdenacaoOfertaCurso.CriadoEm] = new((x, y) => (y, x), SegundaVemAntes: false),
    };

    private readonly ConfiguracaoEndpointFixture _fixture;

    public OrdenacaoPorCadaCampoDasOfertasEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    public static TheoryData<string> Campos { get; } = new(CamposOrdenacaoOfertaCurso.Todos);

    [Theory(DisplayName = "Ordenar por cada campo publicado põe as ofertas na ordem do valor do campo, e o prefixo '-' a inverte")]
    [MemberData(nameof(Campos))]
    public async Task Listar_OrdenadoPorCadaCampo_SegueOValorDoCampo(string campo)
    {
        Cenario cenario = Cenarios[campo];
        string bloco = ApoioDaOrdenacaoAlfabetica.Bloco();
        Guid local = await SemearLocalAsync();
        (Guid primeira, Guid segunda) = await SemearAsDuasAsync(bloco, local, cenario);
        using HttpClient client = _fixture.Factory.CreateClient();

        IReadOnlyList<Guid> crescente = await IdsAsync(client, bloco, campo);
        IReadOnlyList<Guid> decrescente = await IdsAsync(client, bloco, $"-{campo}");

        Guid[] esperada = cenario.SegundaVemAntes ? [segunda, primeira] : [primeira, segunda];
        crescente.Should().Equal(esperada);
        decrescente.Should().Equal(esperada.Reverse());
    }

    private static async Task<IReadOnlyList<Guid>> IdsAsync(HttpClient client, string bloco, string ordenacao)
    {
        using HttpResponseMessage resposta = await client.GetAsync(
            new Uri($"{ApoioDaOrdenacaoAlfabetica.OfertasCurso}?q={bloco}&sort={ordenacao}&limit=100", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        IReadOnlyList<JsonElement> itens = await ApoioDaOrdenacaoAlfabetica.LerItensAsync(resposta);
        return [.. itens.Select(static oferta => oferta.GetProperty("id").GetGuid())];
    }

    private async Task<Guid> SemearLocalAsync()
    {
        LocalOferta local = LocalOferta.Criar(new("CAMPUS_SEDE", null, "1504208", "Marabá", "PA", null, null), InstanteDoLocal).ValorEsperado();
        await PersistirAsync(local);
        return local.Id;
    }

    // O relógio do host grava o criadoEm: cada oferta é gravada num instante próprio, para a ordem de criação não depender de
    // duas gravações caírem em instantes diferentes.
    private async Task<(Guid Primeira, Guid Segunda)> SemearAsDuasAsync(string bloco, Guid local, Cenario cenario)
    {
        RelogioDeTeste relogio = ((ConfiguracaoEndpointFactory)_fixture.Factory).Relogio;
        (OfertaDoCenario daPrimeira, OfertaDoCenario daSegunda) = cenario.Trocar(Primeira, Segunda);
        using IDisposable noPrimeiroInstante = relogio.CongelarEm(InstanteDoLocal);
        Guid primeira = await SemearOfertaAsync(bloco, local, daPrimeira);
        using IDisposable noSegundoInstante = relogio.CongelarEm(InstanteDoLocal.AddSeconds(1));
        return (primeira, await SemearOfertaAsync(bloco, local, daSegunda));
    }

    // Cada oferta é gravada em separado, para que a ordem de criação seja a da gravação.
    private async Task<Guid> SemearOfertaAsync(string bloco, Guid localId, OfertaDoCenario especificacao)
    {
        Curso curso = Curso.Criar($"{bloco}_{especificacao.CursoCodigo}", $"{bloco} {especificacao.CursoNome}", "Bacharelado", "Graduação", null).ValorEsperado();
        await PersistirAsync(curso);
        OfertaCurso oferta = OfertaCurso.Criar(
            curso.Id,
            localId,
            UnidadeOfertante.Criar(Guid.CreateVersion7(), especificacao.Sigla, "Unidade de teste", "CENTRO").ValorEsperado(),
            new DeclaracaoDaOfertaDeCurso(
                $"OFERTA_{Guid.CreateVersion7():N}".ToUpperInvariant(), especificacao.Programa, especificacao.Formato,
                especificacao.Funcionamento, especificacao.RegimeDeTurno, TurnosDoRegime(especificacao.RegimeDeTurno),
                BaseLegal: "Lei de teste")).ValorEsperado();
        await PersistirAsync(oferta);
        return oferta.Id;
    }

    private static string[] TurnosDoRegime(string regime) =>
        regime == "INTEGRAL" ? ["MATUTINO", "VESPERTINO"] : ["MATUTINO"];

    private async Task PersistirAsync(object entidade)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext dbContext = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        dbContext.Add(entidade);
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    private sealed record OfertaDoCenario(
        string CursoNome, string CursoCodigo, string Sigla, string Programa, string Formato, string Funcionamento, string RegimeDeTurno);

    private sealed record Cenario(Func<OfertaDoCenario, OfertaDoCenario, (OfertaDoCenario Primeira, OfertaDoCenario Segunda)> Trocar, bool SegundaVemAntes);
}
