namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// Os pedidos sobre os documentos do recurso no cenário de <see cref="CenarioDoRecursoPeloEndpoint"/>, com o edital do PSR acrescido dos
/// documentos de <see cref="DocumentosNoRecursoDoPsr"/>.
/// </summary>
internal sealed class DocumentosDoRecursoPeloEndpoint : IAsyncDisposable
{
    private const string Recurso = "acesso-arquivo-do-candidato";
    private const string ETag = "\"etag\"";

    private DocumentosDoRecursoPeloEndpoint(CenarioDoRecursoPeloEndpoint cenario) => Cenario = cenario;

    internal CenarioDoRecursoPeloEndpoint Cenario { get; }

    internal static async Task<DocumentosDoRecursoPeloEndpoint> CriarAsync(CascadingFixture fixture) =>
        new(await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture, EditalComDocumentosNoRecurso.Gravar));

    internal static object PedidoDeEnvio(Guid? exigencia = null) =>
        new { exigenciaId = exigencia ?? DocumentosNoRecursoDoPsr.Laudo, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 };

    internal static object PedidoDeConfirmacao() => new { etag = ETag };

    internal Task<HttpResponseMessage> IniciarAsync() =>
        Cenario.PedirAsync(HttpMethod.Post, $"{Cenario.DocumentosDoRecurso}/envios", Recurso, PedidoDeEnvio());

    internal Task<HttpResponseMessage> ConfirmarAsync(Guid arquivo) =>
        Cenario.PedirAsync(HttpMethod.Post, $"{Cenario.DocumentosDoRecurso}/envios/{arquivo}/confirmacao", Recurso, PedidoDeConfirmacao());

    internal Task<HttpResponseMessage> AbrirAsync(Guid arquivo) =>
        Cenario.PedirAsync(HttpMethod.Get, $"{Cenario.DocumentosDoRecurso}/arquivos/{arquivo}/acesso", Recurso);

    internal Task<HttpResponseMessage> RetirarAsync(Guid arquivo) =>
        Cenario.PedirAsync(HttpMethod.Delete, $"{Cenario.DocumentosDoRecurso}/arquivos/{arquivo}", Recurso);

    internal async Task<Guid> EnviarAsync()
    {
        using HttpResponseMessage inicio = await IniciarAsync();
        Guid arquivo = (await CenarioDoRecursoPeloEndpoint.LerAsync(inicio, HttpStatusCode.Created)).GetProperty("arquivoId").GetGuid();
        using HttpResponseMessage confirmacao = await ConfirmarAsync(arquivo);
        JsonElement confirmado = await CenarioDoRecursoPeloEndpoint.LerAsync(confirmacao, HttpStatusCode.OK);
        confirmado.GetProperty("exigenciaId").GetGuid().Should().Be(DocumentosNoRecursoDoPsr.Laudo);

        return arquivo;
    }

    /// <summary>Um arquivo que consta da primeira versão do recurso e ainda espera o resultado da verificação.</summary>
    internal async Task<Guid> EnviarEmVersaoAsync()
    {
        Guid arquivo = await EnviarAsync();
        using HttpResponseMessage recibo = await Cenario.ApresentarAsync(RecursoContraAClassificacaoDoPsr.Pedido());
        await CenarioDoRecursoPeloEndpoint.LerAsync(recibo, HttpStatusCode.Created);

        return arquivo;
    }

    internal async Task VerificarAsync(Guid arquivo, VeredictoDaVerificacao veredicto, SituacaoDoArquivoDoCandidato esperada)
    {
        await Cenario.ReceberResultadoDaVerificacaoAsync(Resultado(arquivo, veredicto));
        for (int tentativa = 0; tentativa < 150 && (await LerAsync(arquivo))!.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao; tentativa++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        (await LerAsync(arquivo))!.Situacao.Should().Be(esperada);
    }

    internal Task<ArquivoDaApresentacao?> LerAsync(Guid arquivo) =>
        Cenario.NoBancoAsync(banco => banco.ArquivosDaApresentacao.AsNoTracking().SingleOrDefaultAsync(a => a.Id == arquivo));

    internal Task<List<Guid?>> RecursosDosDocumentosAsync() => Cenario.NoBancoAsync(banco =>
    {
        IQueryable<InscricaoRecord> inscricoes = banco.Inscricoes;
        return banco.ApresentacoesDeDocumento.AsNoTracking()
            .Where(documento => inscricoes.Any(i => i.Id == documento.InscricaoId && i.ProcessoSeletivoId == Cenario.ProcessoId))
            .Select(static documento => documento.RecursoId).ToListAsync();
    });

    /// <summary>As respostas gravadas da inscrição, qualquer que seja o preenchimento de que façam parte.</summary>
    internal Task<List<Guid>> RespostasDaInscricaoAsync() => Cenario.NoBancoAsync(banco =>
    {
        IQueryable<InscricaoRecord> inscricoes = banco.Inscricoes;
        return banco.RespostasDaInscricao.AsNoTracking()
            .Where(resposta => inscricoes.Any(i => i.Id == resposta.InscricaoId && i.ProcessoSeletivoId == Cenario.ProcessoId))
            .Select(static resposta => resposta.Id).OrderBy(static id => id).ToListAsync();
    });

    public ValueTask DisposeAsync() => Cenario.DisposeAsync();

    private static ResultadoDaVerificacaoDeArquivo Resultado(Guid arquivo, VeredictoDaVerificacao veredicto) => veredicto switch
    {
        VeredictoDaVerificacao.Verificado => new(arquivo, veredicto, MotivoDaRecusa.NaoSeAplica, new string('c', 64), 1024, FormatoDoArquivo.Pdf),
        VeredictoDaVerificacao.Recusado => new(arquivo, veredicto, MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca, null, null, null),
        _ => new(arquivo, veredicto, MotivoDaRecusa.NaoSeAplica, null, null, null),
    };
}
