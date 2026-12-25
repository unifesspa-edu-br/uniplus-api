namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O limite de data que depende do dia do envio, igual na consulta da tela, no rascunho, na abertura e no envio do formulário da
/// convocação. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class LimiteDeDataNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    // 23h30 de 05/02 em Belém, quando em UTC já é dia 06.
    private static readonly DateTimeOffset FimDoDia = new(2026, 2, 6, 2, 30, 0, TimeSpan.Zero);

    private static readonly (string Documento, string? Pessoa)[] DocumentosDaFamilia =
        [("RG", null), ("CPF", null), ("RG_DO_MEMBRO", "mae"), ("CPF_DO_MEMBRO", "mae"), ("CERTIDAO_DO_MENOR", "filho")];

    [Fact(DisplayName = "Com a família respondida, a consulta e a abertura mostram pendentes os documentos, e com eles o envio é aceito")]
    public async Task FamiliaRespondida_MostraPendentesEEnvia()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(FamiliaRespondida_MostraPendentesEEnvia));
        Guid convocacao = await ConvocarAsync(candidata);
        object[] familia = [Candidata, Mae, Filho];

        Situacoes(await PreverAsync(candidata, convocacao, Rascunho(familia))).Should().OnlyContain(static s => s == "PENDENTE");
        await GuardarFamiliaAsync(candidata, convocacao, familia);
        Situacoes(await DocumentosAsync(candidata, convocacao)).Should().OnlyContain(static s => s == "PENDENTE");
        foreach ((string documento, string? pessoa) in DocumentosDaFamilia)
        {
            await AnexarVerificadoAsync(candidata, convocacao, documento, pessoa);
        }

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
    }

    [Fact(DisplayName = "Quem nasce no dia seguinte, no fuso do processo, só é aceito quando o dia vira")]
    public async Task NascimentoNoDiaSeguinte_SoValeQuandoODiaVira()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(NascimentoNoDiaSeguinte_SoValeQuandoODiaVira));
        Guid convocacao = await ConvocarAsync(candidata);
        object[] familia = [Candidata, Pessoa("filho", "FILHO", "2026-02-06")];
        candidata.IrPara(FimDoDia);

        CertidaoDoFilho(await PreverAsync(candidata, convocacao, Rascunho(familia))).Should().Be("PODE_SER_EXIGIDO");
        await ConferirRecusaNoNascimentoAsync(candidata, convocacao, familia);
        candidata.IrPara(FimDoDia.AddHours(1));

        CertidaoDoFilho(await PreverAsync(candidata, convocacao, Rascunho(familia))).Should().Be("PENDENTE");
        await GuardarFamiliaAsync(candidata, convocacao, familia);
        CertidaoDoFilho(await DocumentosAsync(candidata, convocacao)).Should().Be("PENDENTE");
    }

    private static async Task ConferirRecusaNoNascimentoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, object[] familia)
    {
        using HttpResponseMessage recusado = await candidata.SalvarAsync(
            convocacao, Habilitacao, Rascunho(familia), await ETagAsync(candidata, convocacao));
        string corpo = await recusado.Content.ReadAsStringAsync();
        recusado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        JsonSerializer.Deserialize<JsonElement>(corpo).GetProperty("errors").EnumerateArray()
            .Select(static e => e.GetProperty("field").GetString())
            .Should().Contain($"{GrupoDaFamilia}.filho.{IdadeDoMembro.Nascimento}").And.HaveCount(1);
    }

    private static object Rascunho(object[] familia) => new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = familia } };

    private static IEnumerable<string?> Situacoes(JsonElement documentos) =>
        DocumentosDaFamilia.Select(d => Situacao(documentos, d.Documento, d.Pessoa));

    private static string? CertidaoDoFilho(JsonElement documentos) => Situacao(documentos, "CERTIDAO_DO_MENOR", "filho");

    private static string? Situacao(JsonElement documentos, string documento, string? pessoa) =>
        Documento(documentos, documento, pessoa).GetProperty("situacao").GetProperty("codigo").GetString();

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso));
}
