namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>Os arquivos da convocação no formulário aberto e na prévia, pela borda. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class LeituraDosArquivosNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string CpfDoMembro = "CPF_DO_MEMBRO";

    [Fact(DisplayName = "O formulário e a prévia mostram o arquivo confirmado com a situação dele, e o pendente não aparece")]
    public async Task Arquivo_NoFormularioENaPrevia()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Arquivo_NoFormularioENaPrevia));
        Guid convocacao = await ConvocarAsync(candidata);
        Guid arquivo = await IniciarRgAsync(candidata, convocacao);
        Arquivos(Documento(await DocumentosAsync(candidata, convocacao), DocumentoDeTodos)).Should().BeEmpty();

        await ConfirmarAsync(candidata, convocacao, arquivo);

        await ConferirNasDuasLeiturasAsync(candidata, convocacao, arquivo, "EM_VERIFICACAO", podeAlterar: true);
        await VerificarAsync(candidata, arquivo);
        Situacao(Documento(await DocumentosAsync(candidata, convocacao), DocumentoDeTodos)).Should().Be("SATISFEITA");
        Situacao(Documento(await PreverAsync(candidata, convocacao, new { }), DocumentoDeTodos)).Should().Be("SATISFEITA");
        candidata.IrPara(FimDoEnvio.AddDays(1));
        await ConferirNasDuasLeiturasAsync(candidata, convocacao, arquivo, "VERIFICADO", podeAlterar: false);
    }

    [Fact(DisplayName = "O arquivo enviado numa convocação aparece na seguinte")]
    public async Task Arquivo_NaConvocacaoSeguinte()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Arquivo_NaConvocacaoSeguinte));
        Guid primeira = await ConvocarAsync(candidata);
        Guid arquivo = await IniciarRgAsync(candidata, primeira);
        await ConfirmarEVerificarAsync(candidata, primeira, arquivo);

        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("LB_EP");

        await ConferirNasDuasLeiturasAsync(candidata, segunda, arquivo, "VERIFICADO", podeAlterar: true);
        Situacao(Documento(await DocumentosAsync(candidata, segunda), DocumentoDeTodos)).Should().Be("SATISFEITA");
    }

    [Fact(DisplayName = "O CPF verificado da mãe não atende à exigência do irmão")]
    public async Task Arquivo_DaMae_NaoAtendeAoIrmao()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverComFamiliaAsync(nameof(Arquivo_DaMae_NaoAtendeAoIrmao));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Irmao);
        Guid cpf = await ExigenciaAsync(candidata, convocacao, CpfDoMembro, "mae");
        Guid daMae = (await IniciarAsync(candidata, convocacao, Pedido(cpf, "mae"))).Arquivo;
        await ConfirmarEVerificarAsync(candidata, convocacao, daMae);

        JsonElement documentos = await DocumentosAsync(candidata, convocacao);

        Arquivos(Documento(documentos, CpfDoMembro, "mae")).Should().Equal(daMae);
        Situacao(Documento(documentos, CpfDoMembro, "mae")).Should().Be("SATISFEITA");
        Arquivos(Documento(documentos, CpfDoMembro, "irmao")).Should().BeEmpty();
        Situacao(Documento(documentos, CpfDoMembro, "irmao")).Should().Be("PENDENTE");
    }

    [Fact(DisplayName = "Retirar o filho na tela tira os arquivos dele da prévia; gravada a retirada, saem também do formulário")]
    public async Task Filho_Retirado_SaiDaPreviaEDoFormulario()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverComFamiliaAsync(nameof(Filho_Retirado_SaiDaPreviaEDoFormulario));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Filho);
        Guid certidao = await ExigenciaAsync(candidata, convocacao, "CERTIDAO_DO_MENOR", "filho");
        Guid arquivo = (await IniciarAsync(candidata, convocacao, Pedido(certidao, "filho"))).Arquivo;
        await ConfirmarAsync(candidata, convocacao, arquivo);
        object semOFilho = new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = [Candidata, Mae] } };

        TodosOsArquivos(await PreverAsync(candidata, convocacao, semOFilho)).Should().BeEmpty();
        TodosOsArquivos(await DocumentosAsync(candidata, convocacao)).Should().Equal(arquivo);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae);

        TodosOsArquivos(await DocumentosAsync(candidata, convocacao)).Should().BeEmpty();
    }

    private static async Task ConferirNasDuasLeiturasAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo, string situacao, bool podeAlterar)
    {
        JsonElement[] leituras =
            [await DocumentosAsync(candidata, convocacao), await PreverAsync(candidata, convocacao, new { })];
        foreach (JsonElement documento in leituras.Select(static l => Documento(l, DocumentoDeTodos)))
        {
            documento.GetProperty("acoes").GetProperty("podeEnviarArquivo").GetBoolean().Should().Be(podeAlterar);
            JsonElement enviado = documento.GetProperty("arquivos").EnumerateArray().Should().ContainSingle().Which;
            enviado.GetProperty("arquivoId").GetGuid().Should().Be(arquivo);
            Situacao(enviado).Should().Be(situacao);
            enviado.GetProperty("acoes").GetProperty("podeRemover").GetBoolean().Should().Be(podeAlterar);
        }
    }

    private static string? Situacao(JsonElement item) => item.GetProperty("situacao").GetProperty("codigo").GetString();

    private static IEnumerable<Guid> Arquivos(JsonElement documento) =>
        documento.GetProperty("arquivos").EnumerateArray().Select(static a => a.GetProperty("arquivoId").GetGuid());

    private static IEnumerable<Guid> TodosOsArquivos(JsonElement documentos) => Todos(documentos).SelectMany(Arquivos);

    private static async Task<Guid> IniciarRgAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await IniciarAsync(candidata, convocacao, Pedido(await ExigenciaAsync(candidata, convocacao, DocumentoDeTodos)))).Arquivo;

    private static async Task ConfirmarEVerificarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo)
    {
        await ConfirmarAsync(candidata, convocacao, arquivo);
        await VerificarAsync(candidata, arquivo);
    }

    // O verificador de arquivos não roda neste cenário: o resultado dele se grava direto no banco.
    private static Task<int> VerificarAsync(CandidataInscritaDeTeste candidata, Guid arquivoId) => candidata.ConsultarAsync(async db =>
    {
        ArquivoDaApresentacao arquivo = await db.Set<ArquivoDaApresentacao>().SingleAsync(a => a.Id == arquivoId);
        arquivo.RegistrarVerificado(2048, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        return await db.SaveChangesAsync();
    });

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);

    private Task<CandidataInscritaDeTeste> InscreverComFamiliaAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso));
}
