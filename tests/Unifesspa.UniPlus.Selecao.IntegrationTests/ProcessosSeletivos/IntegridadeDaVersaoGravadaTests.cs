namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VersoesDoEnvelopeDeTeste;

/// <summary>
/// A versão da configuração só aceita inclusão; o único jeito de existir uma linha cujos bytes não batem com o resumo
/// gravado é o resumo original acompanhar bytes trocados por fora do agregado.
/// </summary>
public sealed class IntegridadeDaVersaoGravadaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Bytes trocados na coluna, com o resumo original, são recusados antes de qualquer leitura do conteúdo")]
    public async Task BytesTrocadosNaColuna_ReidratacaoRecusaPelaIntegridade()
    {
        ProcessoSeletivo processo = ProcessoPublicado();
        byte[] bytes = BytesDoExemplo();
        VersaoConfiguracao original = ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, bytes);
        await GravarComBytesTrocadosAsync(processo, original, ComPeriodoAdulterado(bytes));

        await using UniPlusDbContext db = fixture.CreateDbContext();
        VersaoConfiguracao lida = await db.VersoesConfiguracao.AsNoTracking().SingleAsync(v => v.Id == original.Id);
        Result<EnvelopeReidratado> resultado = ExemploDeProcessoSeletivo.Registro.Reidratar(lida);

        lida.HashConfiguracao.Should().Be(original.HashConfiguracao);
        lida.ConfiguracaoCongeladaCanonica.Should().NotEqual(bytes);
        resultado.Error!.Code.Should().Be(ErrosCodecEnvelope.IntegridadeViolada);
    }

    private async Task GravarComBytesTrocadosAsync(ProcessoSeletivo processo, VersaoConfiguracao versao, byte[] bytesTrocados)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.Add(processo);
        await db.SaveChangesAsync();
        await InserirAsync(db, versao, bytesTrocados);
    }

    private static Task<int> InserirAsync(UniPlusDbContext db, VersaoConfiguracao v, byte[] bytesTrocados)
    {
        string conteudo = Encoding.UTF8.GetString(bytesTrocados);
        return db.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.versoes_configuracao
                (id, processo_seletivo_id, numero_versao, vigente_a_partir_de, versao_do_formato, algoritmo_hash,
                 bytes_da_configuracao, conteudo_da_configuracao, hash_configuracao, ato_criador_id, ato_criador_hash,
                 ator_usuario_conta_id)
            VALUES
                ({v.Id}, {v.ProcessoSeletivoId}, {v.NumeroVersao}, {v.VigenteAPartirDe}, {v.SchemaVersion}, {v.AlgoritmoHash},
                 {bytesTrocados}, CAST({conteudo} AS jsonb), {v.HashConfiguracao}, {v.AtoCriadorId}, {v.AtoCriadorHash},
                 {v.AtorUsuarioContaId})
            """);
    }

    private static byte[] ComPeriodoAdulterado(byte[] bytes)
    {
        JsonObject adulterado = EnvelopeDosBytes(bytes);
        adulterado["periodo"]!["numero"] = "666/2026";

        return PerfilCanonicoV1.Instancia.Serializar(adulterado);
    }
}
