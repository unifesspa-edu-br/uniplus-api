namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>A consulta dos cálculos registrados e da situação deles pela rota, com o Postgres e a autorização reais.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class ConsultaDosCalculosDaClassificacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public async Task DisposeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        await _host.DisposeAsync();
    }

    [Fact(DisplayName = "A lista vem do cálculo mais recente ao mais antigo, em páginas, e só o mais recente é vigente")]
    public async Task Listar_DuasPaginas()
    {
        Cenario cenario = await PrepararComDoisCalculosAsync();

        using HttpResponseMessage primeira = await ConsultarAsync(_host, RotaDosCalculos(cenario) + "?limit=1&include_total=true");
        using HttpResponseMessage segunda = await ConsultarAsync(_host, LinkDePaginacao.Proximo(primeira)!);

        primeira.Headers.GetValues("X-Total-Count").Should().Equal("2");
        primeira.Headers.CacheControl!.NoStore.Should().BeTrue();
        LinkDePaginacao.Proximo(segunda).Should().BeNull();
        (await UnicoAsync(primeira)).Should().Be((2, true));
        (await UnicoAsync(segunda)).Should().Be((1, false));
    }

    [Fact(DisplayName = "O detalhe soma as vagas de cada curso, dá o nome de cada um e não identifica inscrição")]
    public async Task Obter_SoQuantidades()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        JsonElement calculo = await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        string rota = $"{RotaDosCalculos(cenario)}/{calculo.GetProperty("id").GetGuid()}";

        JsonElement detalhe = await CorpoAsync(await ConsultarAsync(_host, rota), HttpStatusCode.OK);

        detalhe.GetProperty("totais").GetRawText().Should().Be(calculo.GetProperty("totais").GetRawText());
        detalhe.GetProperty("vigente").GetBoolean().Should().BeTrue();
        ConferirCursos([.. detalhe.GetProperty("cursos").EnumerateArray()]);
        detalhe.GetRawText().Should().NotContain("UNI-").And.NotContainAny(cenario.Inscricoes.Values.Select(static id => id.ToString()));
    }

    private static void ConferirCursos(JsonElement[] cursos)
    {
        cursos.Sum(static curso => Numero(curso, "preenchidas")).Should().Be(2);
        cursos.Should().AllSatisfy(ConferirVagasENome);
    }

    private static void ConferirVagasENome(JsonElement curso)
    {
        Numero(curso, "vagas").Should().Be(new[] { "preenchidas", "semCandidato", "emDisputa", "naoCalculadas" }.Sum(campo => Numero(curso, campo)));
        curso.GetProperty("modalidades").EnumerateArray().Sum(static m => Numero(m, "vagas")).Should().Be(Numero(curso, "vagas"));
        curso.GetProperty("nome").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "O cálculo que não existe responde 404 com o código dele; quem só pode calcular não consulta")]
    public async Task Obter_NaoEncontrado()
    {
        Cenario soCalcula = await _apoio.PrepararAsync(PermissaoSelecao.ClassificacaoCalcular);
        using HttpResponseMessage semPermissao = await ConsultarAsync(_host, RotaDosCalculos(soCalcula));
        Cenario cenario = await _apoio.PrepararAsync(PermissaoSelecao.ClassificacaoConsultar);

        JsonElement recusa = await CorpoAsync(await ConsultarAsync(_host, $"{RotaDosCalculos(cenario)}/{Guid.CreateVersion7()}"), HttpStatusCode.NotFound);

        recusa.GetRawText().Should().Contain("uniplus.selecao.classificacao.calculo_nao_encontrado");
        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Sem cálculo, a situação diz as causas que impedem ou que já se pode pedir")]
    public async Task ObterSituacao_SemCalculo()
    {
        Cenario semNotas = await _apoio.PrepararAsync(PermissaoSelecao.ClassificacaoConsultar);
        JsonElement impedida = await SituacaoAsync(semNotas);
        Cenario comNotas = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        JsonElement livre = await SituacaoAsync(comNotas);

        Resumo(impedida).Should().Be(("CALCULO_IMPEDIDO", null, null));
        JsonElement[] causas = [.. impedida.GetProperty("causas").EnumerateArray()];
        causas.Select(static item => item.GetProperty("codigo").GetString()).Should().Equal(
            "uniplus.selecao.notas_do_enem.consulta_do_inep_incompleta",
            "uniplus.selecao.notas_do_enem.importacao_das_notas_nao_confirmada");
        JsonElement causa = causas[0];
        causa.GetProperty("mensagem").GetString().Should().Contain("2 inscrições").And.NotContain("UNI-");
        Resumo(livre).Should().Be(("NAO_CALCULADA", null, null));
        livre.GetProperty("causas").GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "Com as inscrições abertas, a causa sai com o código da recusa, e não com o nome que o domínio dá a ela")]
    public async Task ObterSituacao_InscricoesAbertas_CausaComOCodigoPublico()
    {
        Cenario cenario = await _apoio.PrepararAsync(PermissaoSelecao.ClassificacaoConsultar, fimDasInscricoes: DateTimeOffset.UtcNow.AddDays(5));

        JsonElement situacao = await SituacaoAsync(cenario);

        Resumo(situacao).Should().Be(("CALCULO_IMPEDIDO", null, null));
        situacao.GetProperty("causas").EnumerateArray().Select(static causa => causa.GetProperty("codigo").GetString())
            .Should().Equal("uniplus.selecao.notas_do_enem.inscricoes_em_andamento",
                "uniplus.selecao.notas_do_enem.importacao_das_notas_nao_confirmada");
    }

    [Fact(DisplayName = "Com cálculo, a situação diz que ele está atualizado até os dados mudarem")]
    public async Task ObterSituacao_ComCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        JsonElement calculo = await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);

        JsonElement atualizada = await SituacaoAsync(cenario);
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999996");
        JsonElement alterada = await SituacaoAsync(cenario);

        Resumo(atualizada).Should().Be(("CALCULADA", false, null));
        atualizada.GetProperty("calculoId").GetGuid().Should().Be(calculo.GetProperty("id").GetGuid());
        Resumo(alterada).Should().Be(("CALCULADA", true, "DADOS_ALTERADOS"));
        alterada.GetProperty("causas").GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "O cálculo interrompido por empate tem situação própria, e a pendência surgida depois vem com as causas")]
    public async Task ObterSituacao_InterrompidaPorEmpate()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        Guid semNota = (await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, cenario.Processo, [2], semSegundaOpcao: [2]))[2];
        await GravarInterrompidoAsync(cenario, [.. cenario.Inscricoes.Values, semNota]);

        JsonElement situacao = await SituacaoAsync(cenario);

        Resumo(situacao).Should().Be(("INTERROMPIDA_POR_EMPATE", true, "DADOS_COM_PENDENCIA"));
        situacao.GetProperty("causas").GetArrayLength().Should().BePositive();
    }

    private Task<int> GravarInterrompidoAsync(Cenario cenario, Guid[] inscricoes) => _apoio.NoBancoAsync(async db =>
    {
        CalculoDaClassificacao anterior = await db.CalculosDaClassificacao.AsNoTracking().SingleAsync(c => c.ProcessoSeletivoId == cenario.Processo.ProcessoId);
        db.CalculosDaClassificacao.Add(CalculoDaClassificacao.Registrar(
            OcorrenciaDoItemDoEdital.Criar(anterior.ProcessoSeletivoId, anterior.ItemDoEdital, anterior.CicloDoItem), anterior.NumeroDoCalculo + 1,
            new(anterior.VersaoConfiguracaoId, Guid.CreateVersion7(), new string('b', 64)), ResultadosDaClassificacaoDeTeste.Interrompida(inscricoes),
            new(Marlene, "Servidora de Teste", anterior.CalculadoEm)));
        return await db.SaveChangesAsync();
    });

    private async Task<JsonElement> SituacaoAsync(Cenario cenario) =>
        await CorpoAsync(await ConsultarAsync(_host, RotaDosCalculos(cenario) + "/situacao"), HttpStatusCode.OK);

    private static (string? Situacao, bool? Desatualizado, string? Motivo) Resumo(JsonElement situacao) => (
        situacao.GetProperty("situacao").GetProperty("codigo").GetString(),
        situacao.GetProperty("desatualizado") is { ValueKind: not JsonValueKind.Null } desatualizado ? desatualizado.GetBoolean() : null,
        situacao.GetProperty("motivo") is { ValueKind: not JsonValueKind.Null } motivo ? motivo.GetProperty("codigo").GetString() : null);

    private async Task<Cenario> PrepararComDoisCalculosAsync()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999997");
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        return cenario;
    }

    private static async Task<(int Numero, bool Vigente)> UnicoAsync(HttpResponseMessage resposta)
    {
        JsonElement calculo = (await CorpoAsync(resposta, HttpStatusCode.OK)).EnumerateArray().Should().ContainSingle().Which;
        return (Numero(calculo, "numeroDoCalculo"), calculo.GetProperty("vigente").GetBoolean());
    }

    private static int Numero(JsonElement objeto, string campo) => objeto.GetProperty(campo).GetInt32();
}
