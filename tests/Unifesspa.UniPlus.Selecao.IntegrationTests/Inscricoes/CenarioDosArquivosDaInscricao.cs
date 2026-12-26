namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDosArquivosDaInscricao(InscricaoDbFixture fixture)
{
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly CenarioDaInscricaoGravada _inscricoes = new(fixture);
    public Guid InscricaoId { get; private set; }
    public Guid ArquivoId { get; private set; }
    public Guid CorrecaoPendenteId { get; private set; }
    public Guid ExigenciaId { get; private set; }

    public Task GravarAsync() => GravarNoProcessoAsync(Guid.CreateVersion7());

    public async Task GravarNoProcessoAsync(Guid processoId)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processoId);
        await _inscricoes.GravarAsync(inscricao);
        await using UniPlusDbContext db = _inscricoes.CriarDbContext();
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao.Id).Select(p => p.Id).SingleAsync();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
            Guid.CreateVersion7(), "LAUDO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal)).Construir();
        await GravarDocumentosAsync(db, inscricao.Id, preenchimento, exigencia);
        InscricaoId = inscricao.Id;
        ExigenciaId = exigencia.Id;
    }

    private async Task GravarDocumentosAsync(UniPlusDbContext db, Guid inscricaoId, Guid preenchimentoId, DocumentoExigido exigencia)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimentoId, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), inscricaoId, exigencia,
            "application/pdf", 1024, new RelogioFixo(), TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", new RelogioFixo()).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        DocumentoDaInscricaoRepository repositorio = new(db);
        await repositorio.AdicionarApresentacaoAsync(documento);
        await repositorio.AdicionarArquivoAsync(arquivo);
        AdicionarCorrecaoPendente(db, inscricaoId, preenchimentoId, exigencia);
        await db.SaveChangesAsync();
        ArquivoId = arquivo.Id;
    }

    private void AdicionarCorrecaoPendente(UniPlusDbContext db, Guid inscricaoId, Guid preenchimentoId, DocumentoExigido exigencia)
    {
        CorrecaoPendenteRecord correcao = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            PreenchimentoId = preenchimentoId,
            ConteudoCifrado = [1],
            CreatedAt = Instante,
        };
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, exigencia, null);
        db.CorrecoesPendentes.Add(correcao);
        db.ApresentacoesDaCorrecaoPendente.Add(documento);
        CorrecaoPendenteId = documento.Id;
    }

    public async Task<int> ExecutarAsync(string sql)
    {
        await using NpgsqlConnection conexao = await _inscricoes.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("arquivo", ArquivoId);
        comando.Parameters.AddWithValue("inscricao", InscricaoId);
        comando.Parameters.AddWithValue("correcao", CorrecaoPendenteId);
        comando.Parameters.AddWithValue("exigencia", ExigenciaId);
        comando.Parameters.AddWithValue("instante", Instante);
        return await comando.ExecuteNonQueryAsync();
    }

    public async Task<long> ContarArquivosAsync()
    {
        await using UniPlusDbContext db = _inscricoes.CriarDbContext();
        return await db.ArquivosDaApresentacao.LongCountAsync(a => a.Id == ArquivoId);
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Instante;
    }
}
