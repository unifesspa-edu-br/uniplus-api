namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// A confirmação do documento a publicar contra a exclusão do rascunho dono, no Postgres e no MinIO reais. A confirmação
/// bloqueia o rascunho de modo compartilhado e a exclusão o bloqueia de modo exclusivo, então as duas se ordenam e o resultado
/// é um só; duas confirmações convivem; o bloqueio do rascunho vem antes de tocar o documento.
/// </summary>
public sealed class ConfirmacaoDoDocumentoDoRascunhoConcorrenciaIntegrationTests
    : IClassFixture<ProcessoSeletivoDbFixture>, IClassFixture<MinioContainerFixture>
{
    private const string TestBucket = "uniplus-documentos-rascunho-test";
    private static readonly byte[] ConteudoPdf = [.. "%PDF-1.7 conteúdo do documento do rascunho"u8];

    private readonly ProcessoSeletivoDbFixture _db;
    private readonly ArmazenamentoVerificadoDeTeste _storage;

    public ConfirmacaoDoDocumentoDoRascunhoConcorrenciaIntegrationTests(ProcessoSeletivoDbFixture db, MinioContainerFixture minio)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(minio);
        _db = db;
        _storage = new ArmazenamentoVerificadoDeTeste(minio, TestBucket);
    }

    [Fact(DisplayName = "Duas confirmações do mesmo rascunho mantêm bloqueios compartilhados")]
    public async Task DuasConfirmacoes_NaoSeSerializam()
    {
        await _storage.PrepararAsync();
        await using EnvioDoDocumentoAPublicar envio = await EnvioDoDocumentoAPublicar.NovoDeRascunhoAsync(_db, _storage.Verificados);
        Guid primeiro = (await envio.IniciarEEnviarAsync(ConteudoPdf)).DocumentoAPublicarId;
        Guid segundo = (await envio.IniciarEEnviarAsync(ConteudoPdf)).DocumentoAPublicarId;
        await using IDbContextTransaction transacao = await envio.Context.Database.BeginTransactionAsync();
        (await envio.ConfirmarAsync(primeiro)).IsSuccess.Should().BeTrue();
        await using EnvioDoDocumentoAPublicar outra = envio.EmNovoContexto(_db);
        (await outra.ConfirmarNaTransacaoAsync(segundo, envio.ETag(segundo))).IsSuccess.Should().BeTrue();
        await transacao.CommitAsync();
    }

    [Fact(DisplayName = "A exclusão espera a confirmação e remove o documento em verificação")]
    public async Task ExclusaoEsperaAConfirmacao_DocumentoRemovidoJunto()
    {
        await _storage.PrepararAsync();
        await using EnvioDoDocumentoAPublicar envio = await EnvioDoDocumentoAPublicar.NovoDeRascunhoAsync(_db, _storage.Verificados);
        Guid documentoId = (await envio.IniciarEEnviarAsync(ConteudoPdf)).DocumentoAPublicarId;
        await using IDbContextTransaction transacao = await envio.Context.Database.BeginTransactionAsync();
        (await envio.ConfirmarAsync(documentoId)).IsSuccess.Should().BeTrue();
        await using UniPlusDbContext excluidor = _db.CreateDbContext();
        Task<(Result Resposta, IEnumerable<object> Mensagens)> exclusao = new ExclusaoDoRascunhoDeTeste(excluidor).ExcluirNaTransacaoAsync(envio.ProcessoId);
        await SessaoEsperandoBloqueio.AguardarAsync(_db, "FOR UPDATE");
        await transacao.CommitAsync();
        (await exclusao).Resposta.IsSuccess.Should().BeTrue();
        (await DocumentosDoDonoAsync(envio.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A confirmação que espera a exclusão do rascunho é recusada e não sobra documento de dono inexistente")]
    public async Task ExclusaoEmAndamento_ConfirmacaoRecusada()
    {
        await _storage.PrepararAsync();
        await using EnvioDoDocumentoAPublicar envio = await EnvioDoDocumentoAPublicar.NovoDeRascunhoAsync(_db, _storage.Verificados);
        Guid documentoId = (await envio.IniciarEEnviarAsync(ConteudoPdf)).DocumentoAPublicarId;
        await using TransacaoQueRetemBloqueios exclusao = await TransacaoQueRetemBloqueios.IniciarAsync(_db);
        RascunhoDeProcessoSeletivo rascunho = (await exclusao.Repositorio.ObterParaMutacaoAsync(envio.ProcessoId))!;
        await using EnvioDoDocumentoAPublicar confirmador = envio.EmNovoContexto(_db);
        Task<Result<DocumentoAPublicarDto>> confirmacao = confirmador.ConfirmarNaTransacaoAsync(documentoId, envio.ETag(documentoId));
        await SessaoEsperandoBloqueio.AguardarAsync(_db, "FOR SHARE");

        await ExcluirRascunhoEDocumentosAsync(exclusao, rascunho);

        (await confirmacao).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        (await DocumentosDoDonoAsync(envio.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A confirmação bloqueia o rascunho antes de tocar o documento: rascunho, depois documento")]
    public async Task OrdemDosBloqueios_RascunhoAntesDoDocumento()
    {
        await _storage.PrepararAsync();
        await using EnvioDoDocumentoAPublicar envio = await EnvioDoDocumentoAPublicar.NovoDeRascunhoAsync(_db, _storage.Verificados);
        Guid documentoId = (await envio.IniciarEEnviarAsync(ConteudoPdf)).DocumentoAPublicarId;
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(_db);
        await retida.Repositorio.ObterParaMutacaoAsync(envio.ProcessoId);
        await using EnvioDoDocumentoAPublicar confirmador = envio.EmNovoContexto(_db);
        Task<Result<DocumentoAPublicarDto>> confirmacao = confirmador.ConfirmarNaTransacaoAsync(documentoId, envio.ETag(documentoId));
        await SessaoEsperandoBloqueio.AguardarAsync(_db, "FOR SHARE");

        await DocumentoDeveEstarPendenteESemBloqueioAsync(documentoId);

        await retida.ConfirmarAsync();
        (await confirmacao).IsSuccess.Should().BeTrue();
    }

    private static async Task ExcluirRascunhoEDocumentosAsync(TransacaoQueRetemBloqueios exclusao, RascunhoDeProcessoSeletivo rascunho)
    {
        await new DocumentoAPublicarRepository(exclusao.Contexto).RemoverDoProcessoAsync(rascunho.Id);
        exclusao.Repositorio.Remover(rascunho);
        await exclusao.Contexto.SaveChangesAsync();
        await exclusao.ConfirmarAsync();
    }

    private async Task<IReadOnlyList<DocumentoAPublicar>> DocumentosDoDonoAsync(Guid donoId)
    {
        await using UniPlusDbContext leitura = _db.CreateDbContext();
        return await leitura.DocumentosAPublicar.AsNoTracking().Where(d => d.ProcessoSeletivoId == donoId).ToListAsync();
    }

    private async Task DocumentoDeveEstarPendenteESemBloqueioAsync(Guid documentoId)
    {
        await using NpgsqlConnection conexao = new(_db.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new(
            "SELECT situacao FROM selecao.documentos_a_publicar WHERE id = @id FOR UPDATE NOWAIT", conexao, transacao);
        comando.Parameters.AddWithValue("id", documentoId);

        ((string)(await comando.ExecuteScalarAsync())!).Should().Be(StatusArquivoEnviado.Pendente.Codigo());
    }
}
