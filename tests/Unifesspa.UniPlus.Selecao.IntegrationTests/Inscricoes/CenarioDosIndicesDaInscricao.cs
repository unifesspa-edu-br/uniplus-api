namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

internal sealed class CenarioDosIndicesDaInscricao(InscricaoDbFixture fixture)
{
    private readonly CenarioDosArquivosDaInscricao _arquivos = new(fixture);
    private readonly CenarioDaInscricaoGravada _inscricoes = new(fixture);
    public Guid InscricaoId => _arquivos.InscricaoId;
    public Guid ArquivoId => _arquivos.ArquivoId;
    public Guid ApresentacaoDaCorrecaoPendenteId => _arquivos.CorrecaoPendenteId;
    public Guid PreenchimentoId { get; private set; }
    public Guid CorrecaoPendenteId { get; private set; }
    public const string TextoDaCorrecaoPendente = "Conteúdo fictício da alteração";

    public Task GravarAsync() => GravarNoProcessoAsync(Guid.CreateVersion7());

    /// <summary>Grava o mesmo conteúdo numa inscrição de processo publicado, onde o banco aceita prazo de recurso.</summary>
    public async Task GravarEmProcessoPublicadoAsync() => await GravarNoProcessoAsync(await _inscricoes.PublicarProcessoAsync());

    private async Task GravarNoProcessoAsync(Guid processoId)
    {
        await _arquivos.GravarNoProcessoAsync(processoId);
        await using UniPlusDbContext db = _inscricoes.CriarDbContext();
        PreenchimentoId = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == InscricaoId).Select(p => p.Id).SingleAsync();
        CorrecaoPendenteId = await db.CorrecoesPendentes.Where(a => a.InscricaoId == InscricaoId).Select(a => a.Id).SingleAsync();
        AdicionarLinhas(db);
        await db.SaveChangesAsync();
        await ExecutarAsync("UPDATE selecao.apresentacoes_de_documento SET grupo_codigo = 'COMPOSICAO_FAMILIAR', membro_id = 'pessoa-1' WHERE inscricao_id = @id");
    }

    private void AdicionarLinhas(UniPlusDbContext db)
    {
        db.OcorrenciasDeGrupoDaInscricao.AddRange(
            new OcorrenciaDeGrupoDaInscricaoRecord { Id = Guid.CreateVersion7(), InscricaoId = InscricaoId, PreenchimentoId = PreenchimentoId, GrupoCodigo = "COMPOSICAO_FAMILIAR", MembroId = "pessoa-1", Ordem = 1 },
            new OcorrenciaDeGrupoDaInscricaoRecord { Id = Guid.CreateVersion7(), InscricaoId = InscricaoId, PreenchimentoId = PreenchimentoId, GrupoCodigo = "COMPOSICAO_FAMILIAR", MembroId = "pessoa-2", Ordem = 2 });
        db.RespostasDaInscricao.Add(new RespostaDaInscricaoRecord { Id = Guid.CreateVersion7(), InscricaoId = InscricaoId, PreenchimentoId = PreenchimentoId, DadoCodigo = "JUSTIFICATIVA", Origem = OrigemDaResposta.Informada, Tipo = TipoDoValorDeResposta.Texto, ValorTexto = "Texto fictício" });
        db.EnderecosDaInscricao.Add(new EnderecoDaInscricaoRecord { Id = Guid.CreateVersion7(), InscricaoId = InscricaoId, PreenchimentoId = PreenchimentoId, DadoCodigo = "ENDERECO_RESIDENCIAL", Origem = OrigemDaResposta.Informada });
        db.AceitesDaInscricao.Add(new AceiteDaInscricaoRecord { Id = Guid.CreateVersion7(), InscricaoId = InscricaoId, PreenchimentoId = PreenchimentoId, Ordem = 1, TermoCodigo = "TERMO", VersaoId = Guid.CreateVersion7(), HashVersao = "hash" });
    }

    public async Task<Guid> AcrescentarPrazoDeRecursoAsync()
    {
        await using UniPlusDbContext db = _inscricoes.CriarDbContext();
        Guid processoId = await db.Inscricoes.Where(i => i.Id == InscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
        return await PrazoDeRecursoNoBanco.AcrescentarAsync(db, processoId);
    }

    public UniPlusDbContext CriarDbContext() => _inscricoes.CriarDbContext();

    public async Task<int> ExecutarAsync(string sql)
    {
        await using NpgsqlConnection conexao = await _inscricoes.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", InscricaoId);
        comando.Parameters.AddWithValue("preenchimento", PreenchimentoId);
        comando.Parameters.AddWithValue("correcao", CorrecaoPendenteId);
        comando.Parameters.AddWithValue("apresentacao_correcao", ApresentacaoDaCorrecaoPendenteId);
        comando.Parameters.AddWithValue("arquivo", ArquivoId);
        return await comando.ExecuteNonQueryAsync();
    }

    public async Task DuplicarAsync(string tabela, string mudancas, string filtro = "TRUE")
    {
        string sql = $"""
            INSERT INTO selecao.{tabela}
            SELECT (jsonb_populate_record(NULL::selecao.{tabela}, to_jsonb(t) ||
                jsonb_build_object('id', gen_random_uuid()) || jsonb_build_object({mudancas}))).*
            FROM selecao.{tabela} t WHERE t.inscricao_id = @id AND {filtro} LIMIT 1
            """;
        (await ExecutarAsync(sql)).Should().Be(1);
    }

    public async Task GravarConteudoCifradoAsync()
    {
        byte[] cifrado = await _inscricoes.Encryption.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Encoding.UTF8.GetBytes(TextoDaCorrecaoPendente), CancellationToken.None);
        await using UniPlusDbContext db = _inscricoes.CriarDbContext();
        CorrecaoPendenteRecord correcao = await db.CorrecoesPendentes.SingleAsync(a => a.Id == CorrecaoPendenteId);
        correcao.ConteudoCifrado = cifrado;
        await db.SaveChangesAsync();
    }

    public async Task<byte[]> LerConteudoCifradoAsync()
    {
        List<byte[]> linhas = await _inscricoes.ConsultarAsync("SELECT conteudo_cifrado FROM selecao.correcoes_pendentes_inscricao WHERE inscricao_id = @id", InscricaoId, static l => (byte[])l[0]);
        return linhas.Should().ContainSingle().Subject;
    }

    public async Task<long> ContarAsync(string tabela, string filtro)
    {
        await using NpgsqlConnection conexao = await _inscricoes.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM selecao.{tabela} WHERE {filtro}", conexao);
        comando.Parameters.AddWithValue("id", InscricaoId);
        comando.Parameters.AddWithValue("correcao", CorrecaoPendenteId);
        comando.Parameters.AddWithValue("apresentacao_correcao", ApresentacaoDaCorrecaoPendenteId);
        comando.Parameters.AddWithValue("arquivo", ArquivoId);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    public async Task DescartarRascunhoAsync()
    {
        await using UniPlusDbContext db = _inscricoes.CriarDbContext();
        InscricaoRepository repositorio = _inscricoes.Repositorio(db);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(InscricaoId))!;
        await repositorio.RemoverAsync(inscricao);
        await db.SaveChangesAsync();
    }
}
