namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ComprovanteDeTeste
{
    internal static async Task InserirAsync(UniPlusDbContext banco, Guid[] inscricoes)
    {
        await using NpgsqlConnection conexao = new(banco.Database.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("""
            INSERT INTO selecao.comprovantes_inscricao
                (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos, modalidades)
            SELECT gen_random_uuid(), id, left(replace(id::text, '-', ''), 20), '1970-01-01 00:00:00+00', repeat('a', 64),
                '{}'::jsonb, '{}'::jsonb, '{}'::jsonb, '[]'::jsonb, '[]'::jsonb, @modalidades::jsonb
            FROM unnest(@inscricoes::uuid[]) AS id
            """, conexao);
        comando.Parameters.AddWithValue("inscricoes", inscricoes);
        comando.Parameters.AddWithValue("modalidades", JsonSerializer.Serialize(new[] { new ModalidadeDeConcorrencia("AC", "Ampla concorrência", 1) }));
        await comando.ExecuteNonQueryAsync();
    }
}
