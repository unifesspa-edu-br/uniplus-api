namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

[Collection(CascadingCollection.Name)]
public sealed class RemocaoDeDocumentoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Pessoa = "pessoa.remocao.documento";
    private static readonly TimeProvider Relogio = new RelogioFixo(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly ClienteDoRascunhoDeTeste _cliente = new(fixture);

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Pessoa);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ProcessosPublicar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Remover_ConfirmadoDeProcesso_GravaRemocaoAgendada()
    {
        (Guid processo, Guid documento) = await PrepararProcessoAsync();
        DocumentoAPublicar original = (await LerDocumentoAsync(documento))!;
        DateTimeOffset antes = DateTimeOffset.UtcNow;
        using HttpResponseMessage resposta = await RemoverAsync(Pessoa, processo, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LerDocumentoAsync(documento)).Should().BeNull();
        Envelope mensagem = (await RemocoesPendentesDosDocumentos.ListarAsync(fixture.Factory.Services, processo)).Should().ContainSingle().Subject;
        JsonSerializer.Deserialize<RemoverArquivosDosDocumentosRemovidos>(mensagem.Data!, JsonSerializerOptions.Web)!.Chaves.Should().Equal(original.ObjectKeyConfirmado);
        RemoverArquivosDosDocumentosRemovidos.Atraso.Should().Be(TimeSpan.FromDays(3));
        mensagem.ScheduledTime.Should().BeOnOrAfter(antes + TimeSpan.FromDays(3))
            .And.BeOnOrBefore(DateTimeOffset.UtcNow + TimeSpan.FromDays(3));
    }

    [Theory]
    [InlineData("verificacao")]
    [InlineData("recusado")]
    [InlineData("reenvio")]
    public async Task Remover_DocumentoEmCadaSituacao_ApagaLinha(string situacao)
    {
        (Guid processo, _) = await PrepararProcessoAsync();
        DocumentoAPublicar documento = await SemearAsync(processo, situacao);
        using HttpResponseMessage resposta = await RemoverAsync(Pessoa, processo, documento.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LerDocumentoAsync(documento.Id)).Should().BeNull();
    }

    [Fact]
    public async Task Remover_EmVerificacao_ResultadoPosteriorNaoGravaNada()
    {
        (Guid processo, _) = await PrepararProcessoAsync();
        DocumentoAPublicar documento = await SemearAsync(processo, "verificacao");
        using HttpResponseMessage resposta = await RemoverAsync(Pessoa, processo, documento.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await new EnvioDoDocumentoParaVerificacaoDeTeste(db).RegistrarVerificadoAsync(documento, 1024, new string('a', 64));
        (await LerDocumentoAsync(documento.Id)).Should().BeNull();
    }

    [Fact]
    public async Task Remover_SemPermissao_NaoRevelaNome()
    {
        (Guid processo, _) = await PrepararProcessoAsync();
        DocumentoAPublicar documento = await SemearAsync(processo, "verificacao");
        using HttpResponseMessage resposta = await RemoverAsync("pessoa.sem.permissao", processo, documento.Id);
        using HttpResponseMessage inexistente = await RemoverAsync("pessoa.sem.permissao", processo, Guid.CreateVersion7());
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(resposta.StatusCode);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        JsonObject corpo = SemIdentificadoresDaRequisicao(conteudo);
        JsonObject corpoInexistente = SemIdentificadoresDaRequisicao(await inexistente.Content.ReadAsStringAsync());
        JsonNode.DeepEquals(corpo, corpoInexistente).Should().BeTrue();
        conteudo.Should().NotContain(documento.NomeArquivo);
        (await LerDocumentoAsync(documento.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task Remover_DocumentoDeOutroProcessoOuInexistente_Responde404()
    {
        (Guid processo, _) = await PrepararProcessoAsync();
        (Guid outro, Guid documento) = await PrepararProcessoAsync();
        using HttpResponseMessage resposta = await RemoverAsync(Pessoa, processo, documento);
        using HttpResponseMessage inexistente = await RemoverAsync(Pessoa, processo, Guid.CreateVersion7());
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(resposta.StatusCode);
        (await LerDocumentoAsync(documento))!.ProcessoSeletivoId.Should().Be(outro);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Remover_DocumentoCitadoPorAto_Recusa(bool principal)
    {
        (Guid processo, Guid documentoPrincipal) = await PrepararProcessoAsync();
        DocumentoAPublicar anexo = await SemearAsync(processo, "verificacao");
        await SemearAtoAsync(processo, documentoPrincipal, anexo.Id);
        Guid documento = principal ? documentoPrincipal : anexo.Id;
        using HttpResponseMessage resposta = await RemoverAsync(Pessoa, processo, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.documento_a_publicar.publicado");
        (await LerDocumentoAsync(documento)).Should().NotBeNull();
        (await RemocoesPendentesDosDocumentos.ListarAsync(fixture.Factory.Services, processo)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Remover_DocumentoDeAtoCorrigido_Recusa(bool principal)
    {
        (Guid processo, Guid documento) = await PrepararProcessoAsync();
        DocumentoAPublicar anexo = await SemearAsync(processo, "verificacao");
        DocumentoAPublicar correcao = await SemearAsync(processo, "verificacao");
        await SemearAtoCorrigidoAsync(processo, documento, anexo.Id, correcao.Id);
        using HttpResponseMessage resposta = await RemoverAsync(Pessoa, processo, principal ? documento : anexo.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.documento_a_publicar.publicado");
        (await LerDocumentoAsync(principal ? documento : anexo.Id)).Should().NotBeNull();
        (await RemocoesPendentesDosDocumentos.ListarAsync(fixture.Factory.Services, processo)).Should().BeEmpty();
    }

    private async Task SemearAtoCorrigidoAsync(Guid processo, Guid principal, Guid anexo, Guid correcao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        NovoAtoDoProcesso declaracao = AtoDoProcessoDeTeste.Declaracao(processo, principal, anexo);
        db.AtosDoProcesso.Add(AtoDoProcesso.Registrar(declaracao, DateTimeOffset.UnixEpoch).Value!);
        db.AtosDoProcesso.Add(AtoDoProcesso.Registrar(CorrecaoSemAnexos(declaracao, correcao), DateTimeOffset.UnixEpoch).Value!);
        await db.SaveChangesAsync();
    }

    private static NovoAtoDoProcesso CorrecaoSemAnexos(NovoAtoDoProcesso corrigido, Guid documentoPrincipal) => corrigido with
    {
        AtoId = Guid.CreateVersion7(),
        AtoCorrigidoId = corrigido.AtoId,
        MotivoDaCorrecao = "Correção",
        DocumentoPrincipalId = documentoPrincipal,
        Anexos = []
    };

    private async Task SemearAtoAsync(Guid processo, Guid principal, Guid anexo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.AtosDoProcesso.Add(AtoDoProcessoDeTeste.Criar(processo, principal, anexo));
        await db.SaveChangesAsync();
    }

    private static JsonObject SemIdentificadoresDaRequisicao(string conteudo)
    {
        JsonObject corpo = JsonNode.Parse(conteudo)!.AsObject();
        corpo.Remove("instance");
        corpo.Remove("traceId");
        return corpo;
    }

    private async Task<(Guid Processo, Guid Documento)> PrepararProcessoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Remoção {Guid.CreateVersion7()}", UnidadeAdministradoraOrigemId = UnidadesDeTeste.Ceps.OrigemId });
        return (processo.Id, documento.Id);
    }

    private Task<HttpResponseMessage> RemoverAsync(string pessoa, Guid processo, Guid documento) =>
        ApoioDaRemocaoDeDocumento.RemoverAsync(_cliente, pessoa, processo, documento);

    private async Task<DocumentoAPublicar?> LerDocumentoAsync(Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.DocumentosAPublicar.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id);
    }

    private async Task<DocumentoAPublicar> SemearAsync(Guid processo, string situacao)
    {
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(processo, nomeArquivo: "arquivo.pdf", relogio: Relogio);
        documento.EnviarParaVerificacao("etag-de-teste").IsSuccess.Should().BeTrue();
        if (situacao == "recusado") documento.RegistrarRecusa(Unifesspa.UniPlus.ArquivosEnviados.MotivoDeRecusaDoArquivo.FormatoNaoCorresponde);
        if (situacao == "reenvio") documento.RegistrarReenvioNecessario();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        return documento;
    }
}
