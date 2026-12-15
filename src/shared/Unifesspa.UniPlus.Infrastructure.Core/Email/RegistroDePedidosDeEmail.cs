namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

public sealed class RegistroDePedidosDeEmail(UniPlusDbContext contexto, IUniPlusEncryptionService cifra, TimeProvider relogio, CatalogoDeFinalidadesDeEmail catalogo, ILogger<RegistroDePedidosDeEmail>? logger = null) : IRegistroDePedidosDeEmail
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
        ValidarFinalidades(emails);
        List<PedidoDeEmail> pedidos = [];
        foreach (EnviarEmail email in emails)
        {
            pedidos.Add(await PedidoDeEmail.CriarAsync(email, cifra, relogio.GetUtcNow(), logger, ct).ConfigureAwait(false));
        }

        return await GravarAsync(pedidos, transacao, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mensagens);
        List<object> entrada = mensagens.ToList();
        IReadOnlyList<EntregarEmail> registrados = await RegistrarAsync(entrada.OfType<EnviarEmail>().ToList(), ct).ConfigureAwait(false);
        return ReunirMensagens(entrada, registrados);
    }

    private void ValidarFinalidades(IReadOnlyList<EnviarEmail> emails)
    {
        int recusas = 0;
        foreach (EnviarEmail email in emails)
        {
            if (!catalogo.Reconhece(email.Finalidade)) recusas++;
        }

        if (recusas > 0) throw new ArgumentException("Há finalidades de e-mail fora do catálogo.", nameof(emails));
    }

    private static List<object> ReunirMensagens(List<object> entrada, IReadOnlyList<EntregarEmail> registrados)
    {
        Dictionary<Guid, EntregarEmail> referencias = registrados.ToDictionary(static email => email.Referencia);
        List<object> saida = [];
        foreach (object mensagem in entrada)
        {
            AdicionarMensagem(saida, referencias, mensagem);
        }

        return saida;
    }

    private static void AdicionarMensagem(List<object> saida, Dictionary<Guid, EntregarEmail> referencias, object mensagem)
    {
        if (mensagem is not EnviarEmail email)
        {
            saida.Add(mensagem);
        }
        else if (referencias.Remove(email.MensagemId, out EntregarEmail? referencia))
        {
            saida.Add(referencia);
        }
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
