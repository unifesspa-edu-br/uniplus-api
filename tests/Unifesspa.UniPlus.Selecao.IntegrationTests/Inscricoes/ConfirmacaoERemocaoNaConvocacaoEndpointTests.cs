namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>Confirmar e remover pela borda o arquivo do formulário de uma convocação. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConfirmacaoERemocaoNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string ETagDoArmazenamento = "\"etag-do-put\"";
    private const string CpfDoMembro = "CPF_DO_MEMBRO";
    private const string Documentos = "uniplus.selecao.documento_da_inscricao.";
    private const string ForaDoPrazo = "uniplus.selecao.formulario_processo.envio_fora_do_prazo";

    private static readonly (string?, string) NaoEncontrado = (null, Documentos + "arquivo_nao_encontrado");

    [Fact(DisplayName = "A confirmação põe o arquivo em verificação, muda o ETag do formulário e não se repete")]
    public async Task Confirmar_ArquivoPendente_PoeEmVerificacao()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Confirmar_ArquivoPendente_PoeEmVerificacao));
        Guid convocacao = await ConvocarAsync(candidata);
        Guid arquivo = await IniciarRgAsync(candidata, convocacao);
        string anterior = await ETagAsync(candidata, convocacao);
        int preenchimentos = (await candidata.ContarGravadosAsync()).Preenchimentos;

        await ConfirmarAsync(candidata, convocacao, arquivo);

        await ConferirRascunhoRecusadoAsync(candidata, convocacao, anterior);
        (await candidata.ContarGravadosAsync()).Preenchimentos.Should().Be(preenchimentos);
        await ConferirRecusasAsync(candidata.ConfirmarEnvioAsync(convocacao, Habilitacao, arquivo, ETagDoArmazenamento),
            HttpStatusCode.Conflict, (null, Documentos + "status_invalido_para_confirmacao"));
    }

    [Fact(DisplayName = "O prazo encerrado depois do início recusa a confirmação e se soma ao que o arquivo tem de errado")]
    public async Task Confirmar_PrazoEncerrado_SomaAsRecusas()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Confirmar_PrazoEncerrado_SomaAsRecusas));
        Guid convocacao = await ConvocarAsync(candidata);
        candidata.IrPara(FimDoEnvio.AddMinutes(-1));
        Guid arquivo = await IniciarRgAsync(candidata, convocacao);

        await ConferirSequenciaDaConfirmacaoAsync(candidata, convocacao, arquivo);

        (await SituacaoAsync(candidata, arquivo)).Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
    }

    [Fact(DisplayName = "Fora do prazo o arquivo fica; no prazo é removido com o documento, e o rascunho fica vazio")]
    public async Task Remover_RespeitaOPrazo()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Remover_RespeitaOPrazo));
        Guid convocacao = await ConvocarAsync(candidata);
        Guid arquivo = await IniciarRgAsync(candidata, convocacao);
        await ConfirmarAsync(candidata, convocacao, arquivo);
        candidata.IrPara(FimDoEnvio.AddDays(1));
        await ConferirRecusasAsync(candidata.RemoverArquivoAsync(convocacao, Habilitacao, arquivo), HttpStatusCode.UnprocessableEntity, (null, ForaDoPrazo));
        candidata.IrPara(InicioDoEnvio.AddDays(1));
        string anterior = await ETagAsync(candidata, convocacao);

        await RemoverAsync(candidata, convocacao, arquivo);

        await ConferirRascunhoRecusadoAsync(candidata, convocacao, anterior);
        await ConferirSemArquivosNemApresentacoesAsync(candidata);
        await ConferirRecusasAsync(candidata.RemoverArquivoAsync(convocacao, Habilitacao, arquivo), HttpStatusCode.NotFound, NaoEncontrado);
    }

    [Fact(DisplayName = "O arquivo de outro formulário responde como inexistente")]
    public async Task ConfirmarERemover_ArquivoDeOutroFormulario_NaoEncontrado()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, MontarComPreHabilitacao(nameof(ConfirmarERemover_ArquivoDeOutroFormulario_NaoEncontrado)));
        Guid habilitacao = await ConvocarAsync(candidata);
        Guid preHabilitacao = await candidata.ConvocarNaPreHabilitacaoAsync("LB_EP");
        Guid arquivo = await IniciarRgAsync(candidata, habilitacao);

        await ConferirRecusasAsync(candidata.ConfirmarEnvioAsync(preHabilitacao, "PRE_HABILITACAO", arquivo, ETagDoArmazenamento),
            HttpStatusCode.NotFound, NaoEncontrado);
        await ConferirRecusasAsync(candidata.RemoverArquivoAsync(preHabilitacao, "PRE_HABILITACAO", arquivo),
            HttpStatusCode.NotFound, NaoEncontrado);

        (await ContarArquivosAsync(candidata)).Should().Be(1);
    }

    [Fact(DisplayName = "A rota da convocação não alcança o arquivo da inscrição, nem a da inscrição o da convocação")]
    public async Task Arquivos_DaInscricaoEDaConvocacao_NaoSeAlcancam()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Arquivos_DaInscricaoEDaConvocacao_NaoSeAlcancam));
        Guid convocacao = await ConvocarAsync(candidata);
        Guid daConvocacao = await IniciarRgAsync(candidata, convocacao);
        Guid daInscricao = await GravarArquivoDaInscricaoAsync(candidata);

        await ConferirRecusasAsync(candidata.ConfirmarEnvioAsync(convocacao, Habilitacao, daInscricao, ETagDoArmazenamento),
            HttpStatusCode.NotFound, NaoEncontrado);
        await ConferirRecusasAsync(candidata.RemoverArquivoAsync(convocacao, Habilitacao, daInscricao), HttpStatusCode.NotFound, NaoEncontrado);
        await ConferirRecusasAsync(candidata.ConfirmarNaInscricaoAsync(daConvocacao, ETagDoArmazenamento),
            HttpStatusCode.NotFound, NaoEncontrado);
        await ConferirRecusasAsync(candidata.RemoverNaInscricaoAsync(daConvocacao), HttpStatusCode.NotFound, NaoEncontrado);

        (await ContarArquivosAsync(candidata)).Should().Be(2);
    }

    [Fact(DisplayName = "O arquivo de cada pessoa é só dela: remover o do irmão não toca o CPF da mãe")]
    public async Task Arquivo_DeCadaPessoa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverComFamiliaAsync(nameof(Arquivo_DeCadaPessoa));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Irmao);
        Guid cpf = await ExigenciaAsync(candidata, convocacao, CpfDoMembro, "mae");
        Guid daMae = (await IniciarAsync(candidata, convocacao, Pedido(cpf, "mae"))).Arquivo;
        Guid doIrmao = (await IniciarAsync(candidata, convocacao, Pedido(cpf, "irmao"))).Arquivo;
        await ConfirmarAsync(candidata, convocacao, daMae);

        await RemoverAsync(candidata, convocacao, doIrmao);

        (await SituacaoAsync(candidata, daMae)).Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
        (await ContarApresentacoesAsync(candidata)).Should().Be(1);
    }

    [Fact(DisplayName = "Retirar o filho da família retira os arquivos dele, também o já confirmado")]
    public async Task Filho_Retirado_PerdeOsArquivos()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverComFamiliaAsync(nameof(Filho_Retirado_PerdeOsArquivos));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Filho);
        Guid certidao = await ExigenciaAsync(candidata, convocacao, "CERTIDAO_DO_MENOR", "filho");
        Guid arquivo = (await IniciarAsync(candidata, convocacao, Pedido(certidao, "filho"))).Arquivo;
        await ConfirmarAsync(candidata, convocacao, arquivo);

        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae);

        await ConferirSemArquivosNemApresentacoesAsync(candidata);
    }

    private static async Task ConferirSequenciaDaConfirmacaoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo)
    {
        candidata.IrPara(FimDoEnvio.AddMinutes(1));
        (string?, string) prazo = (null, ForaDoPrazo);
        await ConferirRecusasAsync(candidata.ConfirmarEnvioAsync(convocacao, Habilitacao, arquivo, ETagDoArmazenamento),
            HttpStatusCode.UnprocessableEntity, prazo);
        await ConferirRecusasAsync(candidata.ConfirmarEnvioAsync(convocacao, Habilitacao, arquivo, string.Empty),
            HttpStatusCode.UnprocessableEntity, prazo, (null, Documentos + "etag_obrigatorio"));
        candidata.IrPara(FimDoEnvio.AddDays(1));
        await ConferirRecusasAsync(candidata.ConfirmarEnvioAsync(convocacao, Habilitacao, arquivo, ETagDoArmazenamento),
            HttpStatusCode.UnprocessableEntity, prazo, (null, Documentos + "objeto_nao_encontrado"));
    }

    private static async Task<Guid> IniciarRgAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await IniciarAsync(candidata, convocacao, Pedido(await ExigenciaAsync(candidata, convocacao, DocumentoDeTodos)))).Arquivo;

    private static async Task ConfirmarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo)
    {
        using HttpResponseMessage resposta = await candidata.ConfirmarEnvioAsync(convocacao, Habilitacao, arquivo, ETagDoArmazenamento);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        resposta.Headers.ETag.Should().BeNull();
        corpo.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
    }

    private static async Task RemoverAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo)
    {
        using HttpResponseMessage resposta = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRascunhoRecusadoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string etagAnterior)
    {
        using HttpResponseMessage salvo = await candidata.SalvarAsync(convocacao, Habilitacao, new { }, etagAnterior);
        salvo.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed, await salvo.Content.ReadAsStringAsync());
    }

    private static async Task ConferirSemArquivosNemApresentacoesAsync(CandidataInscritaDeTeste candidata)
    {
        (await ContarArquivosAsync(candidata)).Should().Be(0);
        (await ContarApresentacoesAsync(candidata)).Should().Be(0);
    }

    private static Task<int> ContarArquivosAsync(CandidataInscritaDeTeste candidata) =>
        candidata.ConsultarAsync(db => db.ArquivosDaApresentacao.CountAsync(a => a.InscricaoId == candidata.InscricaoId));

    private static Task<SituacaoDoArquivoDoCandidato> SituacaoAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(db => db.ArquivosDaApresentacao.Where(a => a.Id == arquivo).Select(static a => a.Situacao).SingleAsync());

    // Um documento do preenchimento da inscrição, que o processo do cenário não pede, gravado direto no banco.
    private static Task<Guid> GravarArquivoDaInscricaoAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(async db =>
    {
        DocumentoExigido exigencia = Exigencia(Guid.CreateVersion7(), "DOCUMENTO_DA_INSCRICAO", []);
        Guid preenchimento = await db.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == candidata.InscricaoId && p.ConvocacaoId == null).Select(static p => p.Id).FirstAsync();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(candidata.InscricaoId, preenchimento, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id),
            candidata.InscricaoId, exigencia, "application/pdf", 2048, new RelogioFixo(FimDoEnvio), TimeSpan.FromDays(1)).Value!;
        db.AddRange(documento, arquivo);
        await db.SaveChangesAsync();
        return arquivo.Id;
    });

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);

    private Task<CandidataInscritaDeTeste> InscreverComFamiliaAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso));
}
