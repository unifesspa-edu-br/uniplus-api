namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

public sealed class RegistroDePedidosDeEmail(UniPlusDbContext contexto, IUniPlusEncryptionService cifra, TimeProvider relogio) : IRegistroDePedidosDeEmail
{
    private const string Comando = """
        INSERT INTO plataforma.pedidos_de_email (id, finalidade, situacao, criado_em, atualizado_em, tentativas, conteudo_cifrado)
        VALUES (@id, @finalidade, @situacao, @criado, @atualizado, @tentativas, @conteudo)
        ON CONFLICT (id) DO NOTHING RETURNING id
        """;

    public async Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(emails);
        IDbContextTransaction transacao = contexto.Database.CurrentTransaction
            ?? throw new InvalidOperationException("O registro de pedidos de e-mail exige a transação da operação.");
        List<PedidoDeEmail> pedidos = [];
        foreach (EnviarEmail email in emails)
        {
            pedidos.Add(await PedidoDeEmail.CriarAsync(email, cifra, relogio.GetUtcNow(), ct).ConfigureAwait(false));
        }

        return await GravarAsync(pedidos, transacao, ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<EntregarEmail>> GravarAsync(List<PedidoDeEmail> pedidos, IDbContextTransaction transacao, CancellationToken ct)
    {
        List<EntregarEmail> novos = [];
        foreach (PedidoDeEmail pedido in pedidos)
        {
            if (await InserirAsync(pedido, transacao, ct).ConfigureAwait(false))
            {
                novos.Add(new EntregarEmail(pedido.Id, pedido.Finalidade));
            }
        }

        return novos;
    }

    private async Task<bool> InserirAsync(PedidoDeEmail pedido, IDbContextTransaction transacao, CancellationToken ct)
    {
        DbCommand comando = CriarComando(pedido, transacao);
        await using (comando.ConfigureAwait(false))
        {
            return await comando.ExecuteScalarAsync(ct).ConfigureAwait(false) is Guid;
        }
    }

    private DbCommand CriarComando(PedidoDeEmail pedido, IDbContextTransaction transacao)
    {
        DbCommand comando = contexto.Database.GetDbConnection().CreateCommand();
        comando.Transaction = transacao.GetDbTransaction();
        comando.CommandText = Comando;
        Adicionar(comando, "id", pedido.Id);
        Adicionar(comando, "finalidade", pedido.Finalidade);
        Adicionar(comando, "situacao", (int)pedido.Situacao);
        Adicionar(comando, "criado", pedido.CriadoEm);
        Adicionar(comando, "atualizado", pedido.AtualizadoEm);
        Adicionar(comando, "tentativas", pedido.Tentativas);
        Adicionar(comando, "conteudo", pedido.ConteudoCifrado!);
        return comando;
    }

    private static void Adicionar(DbCommand comando, string nome, object valor)
    {
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = nome;
        parametro.Value = valor;
        comando.Parameters.Add(parametro);
    }
}
