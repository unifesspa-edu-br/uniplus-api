namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosDaInscricao;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Integração real (Postgres e MinIO em containers) dos arquivos do candidato: a leitura sai do bucket definitivo
/// com nome genérico, a limpeza só toca o bucket definitivo, o pendente vencido sai e o em verificação nunca, e a
/// reconciliação tem uma instância só por vez.
/// </summary>
[Trait("Category", "Integration")]
public sealed class DocumentoDaInscricaoIntegrationTests : IClassFixture<InscricaoDbFixture>, IClassFixture<MinioContainerFixture>
{
    private const string BucketDeEnvio = "uniplus-candidato-envio-test";
    private const string BucketDefinitivo = "uniplus-candidato-definitivo-test";

    private static readonly byte[] Pdf = [.. "%PDF-1.7 laudo de teste"u8];

    private readonly InscricaoDbFixture _db;
    private readonly IStorageService _bucketes;
    private readonly ArmazenamentoDeTesteNoMinio _minio;
    private readonly ArquivoDoCandidatoStorageService _storage;

    public DocumentoDaInscricaoIntegrationTests(InscricaoDbFixture db, MinioContainerFixture minio)
    {
        _db = db;
        _minio = new ArmazenamentoDeTesteNoMinio(minio, "uniplus-documentos-test");
        _bucketes = _minio.Bucketes;
        _storage = new ArquivoDoCandidatoStorageService(
            new ArmazenamentoDoCandidato(_bucketes), Options.Create(new ArquivosVerificadosOptions { BucketDeEnvio = BucketDeEnvio, BucketDefinitivo = BucketDefinitivo }));
    }

    private async Task<ArquivoPendenteDaInscricao> PendenteAsync()
    {
        UniPlusDbContext context = _db.CreateDbContext();
        Inscricao inscricao = await GravarInscricaoAsync(context);
        DocumentoExigido laudo = ExigenciaDoLaudo();
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricao.Id, context.PreenchimentosDoFormulario.Local.Single(p => p.InscricaoId == inscricao.Id).Id, laudo, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricao.Id, laudo, "application/pdf", Pdf.Length, TimeProvider.System, PrazosDoArquivoEnviado.Envio).Value!;
        DocumentoDaInscricaoRepository repositorio = new(context);
        await repositorio.AdicionarApresentacaoAsync(apresentacao);
        await repositorio.AdicionarArquivoAsync(arquivo);
        await context.SaveChangesAsync();
        return new ArquivoPendenteDaInscricao(context, repositorio, arquivo);
    }

    private async Task<Inscricao> GravarInscricaoAsync(UniPlusDbContext context)
    {
        InscricaoRepository inscricoes = RepositoriosDaInscricaoDeTeste.Inscricoes(context, _db);
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await inscricoes.AdicionarAsync(inscricao);
        return inscricao;
    }

    private static DocumentoExigido ExigenciaDoLaudo() => DocumentoExigido.Criar(
        Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("exigencia_laudo").Value!,
        new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(Guid.CreateVersion7(), null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
            new IndeferimentoDoDocumento(false, null, []),
            RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!),
            null)).Value!;

    private async Task GravarAsync(string bucket, string chave)
    {
        using MemoryStream conteudo = new(Pdf);
        await _minio.ClienteInterno.EnviarAsync(bucket, chave, conteudo, "application/pdf");
    }

    [Fact(DisplayName = "A URL de leitura entrega o arquivo do bucket definitivo como download, com nome genérico codificado em filename*, sem a chave do objeto")]
    public async Task Leitura_UrlEntregaAttachmentComNomeGenerico()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        ArquivoDaApresentacao arquivo = pendente.Arquivo;
        await GravarAsync(BucketDefinitivo, arquivo.ChaveDefinitivaPrevista);

        string url = await _storage.GerarUrlLeituraAsync(arquivo.ChaveDefinitivaPrevista, "Arquivo 1.pdf", TimeSpan.FromMinutes(1));

        using HttpClient http = new();
        using HttpResponseMessage resposta = await http.GetAsync(new Uri(url));
        resposta.EnsureSuccessStatusCode();
        resposta.Content.Headers.ContentDisposition!.ToString().Should().Be("attachment; filename*=UTF-8''Arquivo%201.pdf");
        (await resposta.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
        resposta.Content.Headers.ContentDisposition.ToString().Should().NotContain(arquivo.Id.ToString("D"));
    }

    [Fact(DisplayName = "A disposição vai na assinatura: trocar attachment por inline na URL de leitura é recusado pelo armazenamento")]
    public async Task Leitura_DisposicaoAdulteradaERecusada()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        await GravarAsync(BucketDefinitivo, pendente.Arquivo.ChaveDefinitivaPrevista);

        string url = await _storage.GerarUrlLeituraAsync(pendente.Arquivo.ChaveDefinitivaPrevista, "Arquivo 1.pdf", TimeSpan.FromMinutes(1));
        string adulterada = url.Replace("attachment", "inline", StringComparison.Ordinal);

        adulterada.Should().NotBe(url, "a disposição está na query da URL assinada");
        using HttpClient http = new();
        using HttpResponseMessage resposta = await http.GetAsync(new Uri(adulterada));
        resposta.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "A URL para ver entrega o PDF como inline, com o tipo do arquivo e sem deixar o navegador adivinhar outro")]
    public async Task Visualizacao_UrlEntregaInlineComOTipoDoArquivo()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        await GravarAsync(BucketDefinitivo, pendente.Arquivo.ChaveDefinitivaPrevista);

        string url = await UrlDeVisualizacaoAsync(pendente.Arquivo);

        using HttpClient http = new();
        using HttpResponseMessage resposta = await http.GetAsync(new Uri(url));
        resposta.EnsureSuccessStatusCode();
        resposta.Content.Headers.ContentDisposition!.ToString().Should().Be("inline; filename*=UTF-8''Arquivo%201.pdf");
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        resposta.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
    }

    [Fact(DisplayName = "A forma de entrega vai na assinatura: trocar inline por attachment na URL para ver é recusado pelo armazenamento")]
    public async Task Visualizacao_DisposicaoAdulteradaERecusada()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        await GravarAsync(BucketDefinitivo, pendente.Arquivo.ChaveDefinitivaPrevista);

        string url = await UrlDeVisualizacaoAsync(pendente.Arquivo);
        string adulterada = url.Replace("inline", "attachment", StringComparison.Ordinal);

        adulterada.Should().NotBe(url, "a disposição está na query da URL assinada");
        using HttpClient http = new();
        using HttpResponseMessage resposta = await http.GetAsync(new Uri(adulterada));
        resposta.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
    }

    private Task<string> UrlDeVisualizacaoAsync(ArquivoDaApresentacao arquivo) => _storage.GerarUrlDeVisualizacaoAsync(
        arquivo.ChaveDefinitivaPrevista, "Arquivo 1.pdf", arquivo.TipoDeMidia, TimeSpan.FromMinutes(1));

    [Fact(DisplayName = "O banco recusa a apresentação sem nome do documento")]
    public async Task Apresentacao_NomeDoDocumentoVazio_BancoRecusa()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        Func<Task> inserir = () => InserirApresentacaoSemNomeAsync(pendente);

        Npgsql.PostgresException erro = (await inserir.Should().ThrowAsync<Exception>()).Which as Npgsql.PostgresException
            ?? throw new InvalidOperationException("O banco devia recusar com uma violação de CHECK.");
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_apresentacoes_de_documento_nome_do_documento_preenchido");
    }

    private static async Task InserirApresentacaoSemNomeAsync(ArquivoPendenteDaInscricao pendente)
    {
        UniPlusDbContext context = pendente.Context;
        Guid preenchimentoId = pendente.Arquivo.ApresentacaoId is { } id
            ? (await context.ApresentacoesDeDocumento.SingleAsync(a => a.Id == id)).PreenchimentoId : throw new InvalidOperationException();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
            Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal)).Construir();
        DateTimeOffset instante = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO selecao.apresentacoes_de_documento (id, inscricao_id, preenchimento_id, exigencia_id, tipo_documento_codigo, nome_do_documento, created_at) " +
            "VALUES ({0}, {1}, {2}, {3}, {4}, ' ', {5})",
            Guid.CreateVersion7(), pendente.Arquivo.InscricaoId, preenchimentoId, exigencia.Id, exigencia.TipoDocumentoCodigo, instante);
    }

    [Fact(DisplayName = "O pendente vencido sai com a apresentação que ficou sem arquivo, e o arquivo em verificação nunca sai")]
    public async Task RemoverPendenteVencido_LimpaAApresentacaoSemArquivo_EPoupaOEmVerificacao()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        using ArquivoPendenteDaInscricao emVerificacao = await PendenteAsync();
        await emVerificacao.ColocarEmVerificacaoAsync();
        DateTimeOffset depoisDoPrazo = DateTimeOffset.UtcNow.AddDays(1);

        (await pendente.Repositorio.RemoverSePendenteVencidoAsync(pendente.Arquivo.Id, depoisDoPrazo)).Should().BeTrue();
        (await emVerificacao.Repositorio.RemoverSePendenteVencidoAsync(emVerificacao.Arquivo.Id, depoisDoPrazo)).Should().BeFalse();

        await using UniPlusDbContext leitura = _db.CreateDbContext();
        (await leitura.ArquivosDaApresentacao.AnyAsync(a => a.Id == pendente.Arquivo.Id)).Should().BeFalse();
        (await leitura.ApresentacoesDeDocumento.AnyAsync(a => a.Id == pendente.Arquivo.ApresentacaoId)).Should().BeFalse();
        (await leitura.ArquivosDaApresentacao.AnyAsync(a => a.Id == emVerificacao.Arquivo.Id)).Should().BeTrue();
    }

    [Fact(DisplayName = "A conclusão da verificação é atômica: só a primeira transição de um arquivo em verificação grava, a segunda não altera a linha")]
    public async Task TentarConcluirVerificacao_SoAPrimeiraTransicaoGrava()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        await pendente.ColocarEmVerificacaoAsync();
        Guid arquivoId = pendente.Arquivo.Id;

        (await pendente.Repositorio.TentarConcluirVerificacaoAsync(arquivoId, SituacaoDoArquivoDoCandidato.Recusado)).Should().BeTrue();
        (await pendente.Repositorio.TentarConcluirVerificacaoAsync(arquivoId, SituacaoDoArquivoDoCandidato.ReenvioNecessario)).Should().BeFalse();

        await using UniPlusDbContext leitura = _db.CreateDbContext();
        (await leitura.ArquivosDaApresentacao.AsNoTracking().SingleAsync(a => a.Id == arquivoId)).Situacao
            .Should().Be(SituacaoDoArquivoDoCandidato.Recusado);
    }

    [Fact(DisplayName = "A rotina apaga só a chave definitiva do arquivo removido e deixa o bucket de envio para a expiração dele")]
    public async Task Rotina_ApagaSoADefinitiva()
    {
        using ArquivoPendenteDaInscricao pendente = await PendenteAsync();
        ArquivoDaApresentacao arquivo = await PrepararParaALimpezaAsync(pendente);

        await Rotina(pendente).ExecutarAsync(CancellationToken.None);

        (await _bucketes.ObterMetadadosAsync(BucketDefinitivo, arquivo.ChaveDefinitivaPrevista)).Should().BeNull();
        (await _bucketes.ObterMetadadosAsync(BucketDeEnvio, arquivo.ObjectKey)).Should().NotBeNull("a API não remove nada do bucket de envio");
        await using UniPlusDbContext leitura = _db.CreateDbContext();
        (await leitura.ArquivosAApagar.AnyAsync(c => c.ObjectKey == arquivo.ChaveDefinitivaPrevista)).Should().BeFalse("a chave sai da agenda");
    }

    [Fact(DisplayName = "Duas réplicas na reconciliação: só a que obtém a exclusividade da transação executa, e a outra executa depois que a primeira termina")]
    public async Task Reconciliacao_ExclusividadePorTransacao()
    {
        await using UniPlusDbContext primeira = _db.CreateDbContext();
        await using UniPlusDbContext segunda = _db.CreateDbContext();
        DocumentoDaInscricaoRepository repoPrimeira = new(primeira), repoSegunda = new(segunda);

        await using (IDbContextTransaction transacao = await primeira.Database.BeginTransactionAsync())
        {
            (await repoPrimeira.TentarObterExclusividadeDaReconciliacaoAsync()).Should().BeTrue();

            await using IDbContextTransaction concorrente = await segunda.Database.BeginTransactionAsync();
            (await repoSegunda.TentarObterExclusividadeDaReconciliacaoAsync()).Should().BeFalse();
        }

        await using IDbContextTransaction depois = await segunda.Database.BeginTransactionAsync();
        (await repoSegunda.TentarObterExclusividadeDaReconciliacaoAsync()).Should().BeTrue("a exclusividade acaba com a transação");
    }

    private async Task<ArquivoDaApresentacao> PrepararParaALimpezaAsync(ArquivoPendenteDaInscricao pendente)
    {
        ArquivoDaApresentacao arquivo = pendente.Arquivo;
        arquivo.Confirmar("\"etag\"", TimeProvider.System).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(Pdf.Length, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        await GravarAsync(BucketDeEnvio, arquivo.ObjectKey);
        await GravarAsync(BucketDefinitivo, arquivo.ChaveDefinitivaPrevista);
        await AgendaDeLimpezaDoArquivoDoCandidato.AgendarAsync(new ArquivosAApagarRepository(pendente.Context), arquivo, DateTimeOffset.UtcNow, CancellationToken.None);
        await pendente.Context.SaveChangesAsync();
        return arquivo;
    }

    private RemocaoDeArquivosPendentesVencidos Rotina(ArquivoPendenteDaInscricao pendente) => new(
        new DocumentoAPublicarRepository(pendente.Context), pendente.Repositorio,
        new TermoAssinadoDaBancaRepository(pendente.Context),
        new RemocaoDeEnviosPendentesVencidos(new RelogioFixo(DateTimeOffset.UtcNow), NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance),
        new RemocaoDosArquivosAApagar(new ArquivosAApagarRepository(pendente.Context), _storage, new RelogioFixo(DateTimeOffset.UtcNow),
            NullLogger<RemocaoDosArquivosAApagar>.Instance));
}
