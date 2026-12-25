namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ComprovanteDeTeste
{
    internal static Task InserirAsync(UniPlusDbContext banco, Guid[] inscricoes) =>
        InserirAsync(banco, inscricoes, [.. inscricoes.Select(static _ => new[] { "AC" })]);

    /// <param name="modalidades">Os códigos das modalidades de cada inscrição, na mesma ordem das inscrições.</param>
    internal static async Task InserirAsync(UniPlusDbContext banco, Guid[] inscricoes, string[][] modalidades)
    {
        await using NpgsqlConnection conexao = new(banco.Database.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("""
            INSERT INTO selecao.comprovantes_inscricao
                (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos, modalidades)
            SELECT gen_random_uuid(), id, left(replace(id::text, '-', ''), 20), '1970-01-01 00:00:00+00', repeat('a', 64),
                '{}'::jsonb, '{}'::jsonb, '{}'::jsonb, '[]'::jsonb, '[]'::jsonb, modalidades::jsonb
            FROM unnest(@inscricoes::uuid[], @modalidades::text[]) AS linha(id, modalidades)
            """, conexao);
        comando.Parameters.AddWithValue("inscricoes", inscricoes);
        comando.Parameters.AddWithValue("modalidades", modalidades.Select(Gravadas).ToArray());
        await comando.ExecuteNonQueryAsync();
    }

    private static string Gravadas(string[] codigos) => JsonSerializer.Serialize(
        codigos.Select(static (codigo, indice) => new ModalidadeDeConcorrencia(codigo, ModalidadesNoCadastroDeTeste.NomeDe(codigo), indice + 1)));
}
