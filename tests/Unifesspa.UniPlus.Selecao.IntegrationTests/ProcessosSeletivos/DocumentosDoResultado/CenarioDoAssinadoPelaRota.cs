namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>Documento pronto e operações da rota para os testes do recebimento.</summary>
internal sealed class CenarioDoAssinadoPelaRota(CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host,
    DocumentoPelaRotaDeTeste rotas, IArmazenamentoDosArquivosVerificados armazenamento)
{
    private static readonly byte[] PdfGerado = [.. "%PDF-1.7 documento fictício"u8];
    private static readonly byte[] PdfAssinado = [.. "%PDF-1.7 documento fictício assinado"u8];
    internal Guid DocumentoId { get; private set; }
    internal Guid ArquivoId { get; private set; }
    internal string Rota => $"{rotas.Rota}/{DocumentoId}/arquivos/{ArquivoId}/assinado";
    internal sealed record ArquivoAssinado(Guid ArquivoId, Guid AssinadoId);

    internal async Task<Guid[]> PartesAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        DocumentoDoResultado documento = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>()
            .Set<DocumentoDoResultado>().Include(item => item.Arquivos).SingleAsync(item => item.Id == DocumentoId);
        return [.. documento.Arquivos.Where(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf)
            .OrderBy(static arquivo => arquivo.Anexo).ThenBy(static arquivo => arquivo.Parte).Select(static arquivo => arquivo.Id)];
    }

    internal async Task<ArquivoAssinado[]> ReceberTodosAsync(Guid[] partes, ArmazenamentoVerificadoDeTeste verificados)
    {
        List<ArquivoAssinado> assinados = [];
        foreach (Guid parte in partes) assinados.Add(new(parte, await ReceberAsync(parte, verificados)));
        return [.. assinados];
    }

    internal async Task<Guid> ReceberAsync(Guid arquivoId, ArmazenamentoVerificadoDeTeste verificados)
    {
        string rota = $"{rotas.Rota}/{DocumentoId}/arquivos/{arquivoId}/assinado";
        Guid id = (await CorpoAsync(await EnviarAsync(HttpMethod.Post, rota), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await CorpoAsync(await EnviarAsync(HttpMethod.Post, $"{rota}/{id}/confirmacao", new { etag = "etag-de-teste" }), HttpStatusCode.OK);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        DocumentoAPublicar arquivo = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<DocumentoAPublicar>().SingleAsync(item => item.Id == id);
        await verificados.GravarVerificadoAsync(arquivo.ChaveDefinitivaPrevista, PdfAssinado, "application/pdf");
        await ConfirmarVerificacaoAsync(id, PdfAssinado);
        return id;
    }

    internal Task<Guid> PrincipalAsync() => PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
        fixture.Factory, rotas.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "ato-ficticio.pdf");

    internal async Task<HttpResponseMessage> PublicarListaAsync(Guid principal, ArquivoAssinado[] assinados, string? assinante = null)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = PublicarAtoAvulsoEndpointTests.Autenticado(HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{rotas.ProcessoId}/produtos-previstos/{rotas.ItemId}/publicacoes");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = CorpoDaPublicacao(principal, assinados, assinante);
        return await cliente.SendAsync(pedido);
    }

    private JsonContent CorpoDaPublicacao(Guid principal, ArquivoAssinado[] assinados, string? assinante) => JsonContent.Create(new
    {
        numero = "7/2026",
        dataDoAto = PublicarAtoAvulsoEndpointTests.HojeEmTexto(),
        documentoPrincipalId = principal,
        assinante,
        politicaDeDivulgacaoConfirmada = true,
        documentoDoResultadoId = DocumentoId,
        arquivosAssinados = assinados
    });

    internal async Task PrepararAsync(DateTimeOffset geradoEm, string nomeDaEspera = "Resultado")
    {
        Guid documentoId = await rotas.PedirSemGerarAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (DocumentoDoResultado documento, DocumentoAPublicar classificacao) = await PrepararDocumentoEArquivosAsync(banco, documentoId, geradoEm, nomeDaEspera);
        await banco.SaveChangesAsync();
        DocumentoId = documento.Id;
        ArquivoId = documento.Arquivos.Single(arquivo => arquivo.DocumentoAPublicarId == classificacao.Id).Id;
    }

    private async Task<(DocumentoDoResultado Documento, DocumentoAPublicar Classificacao)> PrepararDocumentoEArquivosAsync(
        UniPlusDbContext banco, Guid documentoId, DateTimeOffset geradoEm, string nomeDaEspera)
    {
        DocumentoDoResultado documento = await banco.Set<DocumentoDoResultado>().SingleAsync(item => item.Id == documentoId);
        if (geradoEm < documento.PedidoEm) geradoEm = documento.PedidoEm;
        DocumentoAPublicar classificacao = Gerado(geradoEm, "Resultado");
        DocumentoAPublicar espera = Gerado(geradoEm, nomeDaEspera);
        await GravarDocumentosAsync(classificacao, espera);
        DocumentoAPublicar planilha = DocumentosDoResultadoDeTeste.Gravado(rotas.ProcessoId, FormatoDeDocumento.Ods, "Resultado");
        DocumentoAPublicar planilhaDaEspera = DocumentosDoResultadoDeTeste.Gravado(rotas.ProcessoId, FormatoDeDocumento.Ods, nomeDaEspera);
        banco.AddRange(classificacao, espera, planilha, planilhaDaEspera);
        List<ArquivoGerado> arquivos = [new(AnexoDoResultado.Classificacao, 1, 1, classificacao, rotas.Inscricoes),
            new(AnexoDoResultado.ListaDeEspera, 1, 1, espera, []),
            new(AnexoDoResultado.Classificacao, 1, 1, planilha, rotas.Inscricoes),
            new(AnexoDoResultado.ListaDeEspera, 1, 1, planilhaDaEspera, [])];
        documento.Concluir(arquivos, geradoEm).Should().BeTrue();
        return (documento, classificacao);
    }

    private async Task GravarDocumentosAsync(DocumentoAPublicar classificacao, DocumentoAPublicar espera)
    {
        await armazenamento.GravarAsync(classificacao.ChaveDefinitivaPrevista, PdfGerado, "application/pdf");
        await armazenamento.GravarAsync(espera.ChaveDefinitivaPrevista, PdfGerado, "application/pdf");
    }

    private DocumentoAPublicar Gerado(DateTimeOffset instante, string nome)
    {
        DocumentoAPublicar arquivo = DocumentoAPublicar.IniciarGerado(rotas.ProcessoId, nome, FormatoDeDocumento.Pdf, instante.AddMinutes(10));
        arquivo.RegistrarGerado(PdfGerado.Length, Convert.ToHexStringLower(SHA256.HashData(PdfGerado)), instante);
        return arquivo;
    }

    internal async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string endereco, object? corpo = null)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(endereco, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, DocumentoPelaRotaDeTeste.Marlene);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    internal async Task<Guid> IniciarAsync() => (await CorpoAsync(await EnviarAsync(HttpMethod.Post, Rota), HttpStatusCode.Created))
        .GetProperty("id").GetGuid();

    internal async Task AlterarDadosAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoDoResultado documento = await banco.Set<DocumentoDoResultado>().SingleAsync(item => item.Id == DocumentoId);
        CalculoDaClassificacao calculo = await CenarioDoCalculoDaClassificacao.LerAsync(banco, documento.CalculoId!.Value);
        ParecerDaClassificacao anterior = await banco.Set<ParecerDaClassificacao>().FirstAsync(item => item.CalculoId == calculo.Id);
        SituacaoDaPessoaNoCalculo pessoa = SituacaoDaPessoaNoCalculo.DasPessoas(calculo, [anterior.InscricaoId]).Single();
        ConteudoDoParecerDaClassificacao conteudo = new(anterior.MotivoId, ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, null);
        banco.Set<ParecerDaClassificacao>().Add(ParecerDaClassificacao.Registrar(calculo, pessoa, anterior.BancaId, conteudo,
            new("conta-ficticia", "Avaliadora de Teste", DateTimeOffset.UtcNow), anterior.Id));
        await banco.SaveChangesAsync();
    }

    internal async Task<int> ContarAssinadosAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid processo = rotas.ProcessoId;
        return await banco.Set<DocumentoAPublicar>().CountAsync(item => item.ProcessoSeletivoId == processo && item.ArquivoGeradoId != null);
    }

    internal async Task ConfirmarVerificacaoAsync(Guid assinadoId, byte[] conteudo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar assinado = await banco.Set<DocumentoAPublicar>().SingleAsync(item => item.Id == assinadoId);
        assinado.RegistrarVerificado(conteudo.Length, Convert.ToHexStringLower(SHA256.HashData(conteudo)),
            DateTimeOffset.UtcNow, assinado.ChaveDefinitivaPrevista, true).Should().BeTrue();
        await banco.SaveChangesAsync();
    }

    internal async Task PublicarAsync(bool comCalculo, Guid? anexo = null)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoDoResultado documento = await banco.Set<DocumentoDoResultado>().SingleAsync(item => item.Id == DocumentoId);
        CalculoDaClassificacao calculo = await banco.Set<CalculoDaClassificacao>().SingleAsync(item => item.Id == documento.CalculoId);
        DocumentoAPublicar principal = DocumentoAPublicar.IniciarPendente(rotas.ProcessoId, FinalidadeDoDocumento.DocumentoDeAto,
            "resultado.pdf", "application/pdf", TimeProvider.System, TimeSpan.FromMinutes(15)).Value ?? throw new InvalidOperationException();
        new DocumentoAPublicarConfirmadoDeTeste(principal).Confirmar(2048, new string('c', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        AtoDoProcesso ato = CriarAto(calculo, principal.Id, anexo);
        banco.AddRange(principal, ato);
        if (comCalculo) banco.Set<PublicacaoDoCalculo>().Add(PublicacaoDoCalculo.Registrar(ato, calculo.Id, DocumentosDoResultadoDeTeste.ItemDe(calculo)));
        await banco.SaveChangesAsync();
    }

    private AtoDoProcesso CriarAto(CalculoDaClassificacao calculo, Guid principal, Guid? anexo) => AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
        Guid.CreateVersion7(), rotas.ProcessoId, "RESULTADO", "Resultado", "1/2027", new DateOnly(2027, 1, 20), "Responsável fictício", "ceps", "processo",
        principal, anexo is { } id ? [new(id, "Lista assinada")] : [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(
            IdentidadeDoItemDoEdital.DaChaveGravada(calculo.ItemDoEdital), calculo.CicloDoItem, null)), DateTimeOffset.UtcNow).Value
        ?? throw new InvalidOperationException("Não foi possível registrar o ato.");

}
