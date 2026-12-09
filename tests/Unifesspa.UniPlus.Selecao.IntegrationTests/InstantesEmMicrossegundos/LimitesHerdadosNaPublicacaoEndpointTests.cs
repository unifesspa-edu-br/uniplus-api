namespace Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class LimitesHerdadosNaPublicacaoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private const int Megabyte = 1024 * 1024;
    private InstantesEmResiduoApiFactory Fabrica => fixture.Factory;

    [Fact]
    public async Task Publicar_TipoEditadoAntesEDepois_CongelaLimitesVigentesEAplicaNoEnvio()
    {
        TipoDocumento tipo = await CriarTipoAsync();
        (Guid processo, Guid edital, Guid exigencia) = await DefinirAsync(tipo);
        await AlterarTipoAsync(tipo.Id, ["PDF", "PNG"], 8 * Megabyte);
        await ProcessoPublicadoComExigenciaDeDocumento.PublicarAsync(Fabrica, processo, edital);
        await ConferirVersaoAsync(processo, exigencia);
        await AlterarTipoAsync(tipo.Id, ["JPEG"], 2 * Megabyte);
        await ConferirVersaoAsync(processo, exigencia);
        await ConferirEnvioAsync(processo, exigencia);
    }

    private async Task<TipoDocumento> CriarTipoAsync()
    {
        string codigo = $"TIPO_{Guid.CreateVersion7():N}".ToUpperInvariant();
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(codigo, "Comprovante", null, "PESSOAL",
            ["PDF"], 5 * Megabyte, ClassificacaoDeProtecao.Pessoal, "Comprovação documental do candidato.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        await using AsyncServiceScope escopo = Fabrica.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Add(tipo);
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();
        return tipo;
    }

    private async Task<(Guid, Guid, Guid)> DefinirAsync(TipoDocumento tipo)
    {
        RequisitosDoDocumento baseRequisitos = RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!);
        RequisitosDoDocumento requisitos = RequisitosDoDocumento.Declarar(new(null, null), new(["PDF"], [], 5 * Megabyte),
            baseRequisitos.PrazoDeEmissao, baseRequisitos.Validade).Value!;
        CopiaDoTipoDeDocumento copia = new(tipo.Id, tipo.Codigo.Valor, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.Pessoal);
        return await ProcessoPublicadoComExigenciaDeDocumento.DefinirAsync(Fabrica, copia, requisitos);
    }

    private async Task AlterarTipoAsync(Guid id, string[] formatos, int tamanho)
    {
        await using AsyncServiceScope escopo = Fabrica.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoDocumento tipo = await db.Set<TipoDocumento>().SingleAsync(t => t.Id == id);
        tipo.Atualizar(new DeclaracaoDoTipoDocumento(tipo.Codigo.Valor, tipo.Nome, tipo.Descricao, tipo.Categoria,
            formatos, tamanho, tipo.ClassificacaoProtecao, tipo.FinalidadeTratamento, tipo.HipoteseLegal)).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    }

    private async Task ConferirVersaoAsync(Guid processo, Guid exigencia)
    {
        await using AsyncServiceScope escopo = Fabrica.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await db.Set<VersaoConfiguracao>().AsNoTracking().SingleAsync(v => v.ProcessoSeletivoId == processo);
        EnvelopeReidratado envelope = escopo.ServiceProvider.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(versao).Value!;
        DocumentoExigido documento = envelope.Configuracao.Exigencias.DocumentosExigidos.Single(d => d.Id == exigencia);
        documento.TamanhoMaximoBytes.Should().Be(8 * Megabyte);
        ArquivoDaApresentacao.FormatosAceitosPor(documento).Should().BeEquivalentTo([FormatoPermitido.Pdf, FormatoPermitido.Png]);
    }

    private async Task ConferirEnvioAsync(Guid processo, Guid exigencia)
    {
        using HttpResponseMessage inscricao = await EnviarAsync(HttpMethod.Post, $"/api/selecao/processos-seletivos/{processo}/inscricao", "inscricao", null);
        inscricao.StatusCode.Should().Be(HttpStatusCode.OK, await inscricao.Content.ReadAsStringAsync());
        await ConferirRespostaAsync(processo, exigencia, "application/pdf", 8 * Megabyte, HttpStatusCode.Created, null);
        await ConferirRespostaAsync(processo, exigencia, "image/png", 8 * Megabyte, HttpStatusCode.Created, null);
        await ConferirRespostaAsync(processo, exigencia, "application/pdf", (8 * Megabyte) + 1, HttpStatusCode.UnprocessableEntity, "tamanho_excedido");
        await ConferirRespostaAsync(processo, exigencia, "image/jpeg", Megabyte, HttpStatusCode.UnprocessableEntity, "formato_nao_aceito_pela_exigencia");
    }

    private async Task ConferirRespostaAsync(Guid processo, Guid exigencia, string midia, int tamanho, HttpStatusCode esperado, string? codigo)
    {
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo}/inscricao/documentos/envios", null,
            new { exigenciaId = exigencia, tipoDeMidia = midia, tamanhoBytes = tamanho });
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);
        if (codigo is not null) corpo.Should().Contain(codigo);
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, string? recurso, object? corpo)
    {
        using HttpClient client = Fabrica.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "sub-limites-herdados");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", recurso is null ? "application/json" : $"application/vnd.uniplus.{recurso}.v1+json");
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await client.SendAsync(pedido);
    }
}
