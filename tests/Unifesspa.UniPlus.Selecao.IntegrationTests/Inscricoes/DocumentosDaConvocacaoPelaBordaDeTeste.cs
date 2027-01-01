namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static ProcessoComHabilitacaoDeTeste;

/// <summary>Os passos pela borda que os testes dos documentos da convocação repetem. Pessoas fictícias.</summary>
internal static class DocumentosDaConvocacaoPelaBordaDeTeste
{
    internal const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;
    internal const string ETagDoArmazenamento = "\"etag-do-put\"";

    internal static readonly object Candidata = Pessoa("candidata", CandidatoComoMembro.ProprioCandidato, "2000-01-01");
    internal static readonly object Mae = Pessoa("mae", "PAI_OU_MAE", "1975-05-12");
    internal static readonly object Filho = Pessoa("filho", "FILHO", "2020-03-03");
    internal static readonly object Irmao = Pessoa("irmao", "IRMAO", "2014-08-20");

    internal static object Pedido(Guid exigencia, string? pessoa = null, Guid? apresentacao = null) => new
    {
        exigenciaId = exigencia,
        ocorrenciaId = pessoa,
        apresentacaoId = apresentacao,
        tipoDeMidia = "application/pdf",
        tamanhoBytes = 2048,
    };

    /// <summary>Inicia o envio, confere o 201 e devolve o arquivo e a apresentação que o recebeu.</summary>
    internal static async Task<(Guid Arquivo, Guid Apresentacao)> IniciarAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, object pedido)
    {
        using HttpResponseMessage resposta = await candidata.IniciarEnvioAsync(convocacao, Habilitacao, pedido);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        return (corpo.GetProperty("arquivoId").GetGuid(), corpo.GetProperty("apresentacaoId").GetGuid());
    }

    /// <summary>Confere o status e todas as recusas; uma só, sem campo, vem na raiz do problema.</summary>
    internal static async Task ConferirRecusasAsync(
        Task<HttpResponseMessage> pedido, HttpStatusCode status, params (string?, string)[] esperadas)
    {
        using HttpResponseMessage resposta = await pedido;
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(status, corpo.ToString());
        Recusas(corpo).Should().Equal(esperadas);
    }

    internal static async Task ConfirmarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo)
    {
        using HttpResponseMessage resposta = await candidata.ConfirmarEnvioAsync(convocacao, Habilitacao, arquivo, ETagDoArmazenamento);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        resposta.Headers.ETag.Should().BeNull();
        corpo.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
    }

    // O verificador de arquivos não roda neste cenário: o resultado dele se grava direto no banco.
    internal static Task<int> VerificarAsync(CandidataInscritaDeTeste candidata, Guid arquivoId, char conteudo = 'a') => candidata.ConsultarAsync(async db =>
    {
        ArquivoDaApresentacao arquivo = await db.Set<ArquivoDaApresentacao>().SingleAsync(a => a.Id == arquivoId);
        arquivo.RegistrarVerificado(2048, new string(conteudo, 64), FormatoPermitido.Pdf).Should().BeTrue();
        return await db.SaveChangesAsync();
    });

    /// <summary>Envia, confirma e verifica um arquivo do documento, para ele contar no envio do formulário.</summary>
    internal static async Task<(Guid Arquivo, Guid Apresentacao)> AnexarVerificadoAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, string documento, string? pessoa = null, char conteudo = 'a')
    {
        Guid exigencia = await ExigenciaAsync(candidata, convocacao, documento, pessoa);
        (Guid Arquivo, Guid Apresentacao) iniciado = await IniciarAsync(candidata, convocacao, Pedido(exigencia, pessoa));
        await ConfirmarAsync(candidata, convocacao, iniciado.Arquivo);
        await VerificarAsync(candidata, iniciado.Arquivo, conteudo);
        return iniciado;
    }

    /// <summary>Envia o formulário como está guardado, confere o 200 e devolve o recibo e o ETag novo.</summary>
    internal static async Task<(JsonElement Recibo, string ETag)> EnviarAceitoAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, string etag, string? chave = null)
    {
        using HttpResponseMessage enviado = await candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, etag, chave);
        JsonElement recibo = await enviado.Content.ReadFromJsonAsync<JsonElement>();
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, recibo.ToString());
        return (recibo, enviado.Headers.ETag!.ToString());
    }

    /// <summary>Os comprovantes que a convocação emitiu, do primeiro ao último.</summary>
    internal static Task<List<ComprovanteInscricao>> ComprovantesAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        candidata.ConsultarAsync(db => db.Set<ComprovanteInscricao>().AsNoTracking()
            .Where(c => c.InscricaoId == candidata.InscricaoId && c.ConvocacaoId == convocacao)
            .OrderBy(static c => c.Instante)
            .ToListAsync());

    /// <summary>Os documentos da prévia do formulário com o que está na tela.</summary>
    internal static async Task<JsonElement> PreverAsync(CandidataInscritaDeTeste candidata, Guid convocacao, object naTela)
    {
        using HttpResponseMessage previa = await candidata.AvaliarAsync(convocacao, Habilitacao, naTela);
        JsonElement corpo = await previa.Content.ReadFromJsonAsync<JsonElement>();
        previa.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }

    internal static async Task<JsonElement> DocumentosAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await AbrirAsync(candidata, convocacao)).GetProperty("documentos");

    internal static IEnumerable<JsonElement> Todos(JsonElement documentos) => documentos.GetProperty("fases").EnumerateArray()
        .SelectMany(static fase => fase.GetProperty("documentos").EnumerateArray());

    internal static JsonElement Documento(JsonElement documentos, string codigo, string? pessoa = null) => Todos(documentos)
        .First(d => d.GetProperty("tipoDocumentoCodigo").GetString() == codigo && d.GetProperty("ocorrenciaId").GetString() == pessoa);

    internal static async Task<JsonElement> AbrirAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage aberto = await candidata.AbrirAsync(convocacao, Habilitacao);
        JsonElement corpo = await aberto.Content.ReadFromJsonAsync<JsonElement>();
        aberto.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }

    internal static async Task<string> ETagAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await AbrirAsync(candidata, convocacao)).GetProperty("eTag").GetString()!;

    internal static async Task<Guid> ExigenciaAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, string documento, string? pessoa = null) =>
        Documento(await DocumentosAsync(candidata, convocacao), documento, pessoa).GetProperty("exigenciaId").GetGuid();

    internal static async Task GuardarFamiliaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, params object[] familia)
    {
        object rascunho = new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = familia } };
        using HttpResponseMessage salvo = await candidata.SalvarAsync(convocacao, Habilitacao, rascunho, await ETagAsync(candidata, convocacao));
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
    }

    internal static Task<int> ContarApresentacoesAsync(CandidataInscritaDeTeste candidata) =>
        candidata.ConsultarAsync(db => db.ApresentacoesDeDocumento.CountAsync(a => a.InscricaoId == candidata.InscricaoId));

    internal static Task<int> ContarCorrecoesAsync(CandidataInscritaDeTeste candidata) =>
        candidata.ConsultarAsync(db => db.CorrecoesPendentes.CountAsync(c => c.InscricaoId == candidata.InscricaoId));

    internal static async Task<Guid> ConvocarAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];

    /// <summary>Retira um arquivo enviado e anexa outro verificado para o mesmo documento e a mesma pessoa.</summary>
    internal static async Task<Guid> TrocarAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, Guid antigo, string documento, string? pessoa = null)
    {
        using HttpResponseMessage removido = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, antigo);
        removido.IsSuccessStatusCode.Should().BeTrue(await removido.Content.ReadAsStringAsync());
        return (await AnexarVerificadoAsync(candidata, convocacao, documento, pessoa)).Arquivo;
    }

    private static IEnumerable<(string?, string)> Recusas(JsonElement corpo) => corpo.TryGetProperty("errors", out JsonElement erros)
        ? erros.EnumerateArray().Select(static e =>
            (e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, e.GetProperty("code").GetString()!))
        : [(null, corpo.GetProperty("code").GetString()!)];

    internal static object Pessoa(string id, string parentesco, string nascimento) => new
    {
        id,
        respostas = new Dictionary<string, string>
        {
            [ProcessoComFamiliaNaHabilitacaoDeTeste.Parentesco] = parentesco,
            [IdadeDoMembro.Nascimento] = nascimento,
        },
    };
}
