namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using Wolverine;

public sealed class RegistroDePedidosDeEmail(UniPlusDbContext contexto, IUniPlusEncryptionService cifra, TimeProvider relogio, CatalogoDeFinalidadesDeEmail catalogo, IOptions<EmailSmtpOptions> smtp, ILogger<RegistroDePedidosDeEmail>? logger = null) : IRegistroDePedidosDeEmail, IRegistroDeAceiteIncertoDeEmail
{
    private const string Comando = """
        INSERT INTO plataforma.pedidos_de_email (id, finalidade, situacao, criado_em, atualizado_em, tentativas, conteudo_cifrado, incerto_em)
        VALUES (@id, @finalidade, @situacao, @criado, @atualizado, @tentativas, @conteudo, @incerto)
        ON CONFLICT (id) DO NOTHING RETURNING id
        """;

    private const string ComandoDeCancelamento = """
        UPDATE plataforma.pedidos_de_email
        SET situacao = @cancelado, conteudo_cifrado = NULL, reservado_ate = NULL, atualizado_em = @agora
        WHERE id = ANY(@ids) AND situacao = @pendente AND envio_iniciado_em IS NULL
        """;

    public async Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(emails);
        if (emails.Any(email => catalogo.PrazoCurtoDe(email.Finalidade) is not null))
        {
            throw new InvalidOperationException("E-mail de prazo curto sai por ConverterAsync, que escolhe a fila dele.");
        }

        return await RegistrarPedidosAsync(emails, ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<EntregarEmail>> RegistrarPedidosAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct)
    {
        IDbContextTransaction transacao = ExigirTransacao();
        ValidarFinalidades(emails);
        List<PedidoDeEmail> pedidos = [];
        foreach (EnviarEmail email in emails)
        {
            pedidos.Add(await PedidoDeEmail.CriarAsync(email, cifra, relogio.GetUtcNow(), logger, ct).ConfigureAwait(false));
        }

        return await GravarAsync(pedidos, transacao, ct).ConfigureAwait(false);
    }

    internal async Task<bool> RegistrarComAceiteIncertoAsync(EnviarEmail email, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(email);
        IDbContextTransaction transacao = ExigirTransacao();
        ValidarFinalidades([email]);
        DateTimeOffset instante = relogio.GetUtcNow();
        PedidoDeEmail pedido = await PedidoDeEmail.CriarAsync(email, cifra, instante, logger, ct).ConfigureAwait(false);
        pedido.MarcarComoAceiteIncerto(instante);
        return await InserirAsync(pedido, transacao, ct).ConfigureAwait(false);
    }

    Task<bool> IRegistroDeAceiteIncertoDeEmail.RegistrarComAceiteIncertoAsync(EnviarEmail email, CancellationToken ct) =>
        RegistrarComAceiteIncertoAsync(email, ct);

    public async Task<int> CancelarNaoIniciadosAsync(IReadOnlyCollection<Guid> pedidos, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        IDbContextTransaction transacao = ExigirTransacao();
        if (pedidos.Count == 0)
        {
            return 0;
        }

        DbCommand comando = CriarComandoDeCancelamento(pedidos, transacao);
        await using (comando.ConfigureAwait(false))
        {
            return await comando.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mensagens);
        List<object> entrada = mensagens.ToList();
        IReadOnlyList<EntregarEmail> registrados = await RegistrarPedidosAsync(entrada.OfType<EnviarEmail>().ToList(), ct).ConfigureAwait(false);
        return ReunirMensagens(entrada, registrados).ConvertAll(Destinar);
    }

    private object Destinar(object mensagem) =>
        mensagem is EntregarEmail email && RegraDeEntrega.FilaPropriaDe(catalogo, email.Finalidade, smtp.Value.EnviosSimultaneos) is { } fila
            ? email.ToEndpoint(fila)
            : mensagem;

    private IDbContextTransaction ExigirTransacao() =>
        contexto.Database.CurrentTransaction
            ?? throw new InvalidOperationException("O registro de pedidos de e-mail exige a transação da operação.");

    private DbCommand CriarComandoDeCancelamento(IReadOnlyCollection<Guid> pedidos, IDbContextTransaction transacao)
    {
        DbCommand comando = contexto.Database.GetDbConnection().CreateCommand();
        comando.Transaction = transacao.GetDbTransaction();
        comando.CommandText = ComandoDeCancelamento;
        Adicionar(comando, "ids", pedidos.ToArray());
        Adicionar(comando, "pendente", (int)SituacaoDoPedidoDeEmail.Pendente);
        Adicionar(comando, "cancelado", (int)SituacaoDoPedidoDeEmail.Cancelado);
        Adicionar(comando, "agora", relogio.GetUtcNow());
        return comando;
    }

    private void ValidarFinalidades(IReadOnlyList<EnviarEmail> emails)
    {
        if (emails.Any(email => !catalogo.Reconhece(email.Finalidade)))
        {
            throw new FinalidadeDeEmailDesconhecidaException();
        }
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
        Adicionar(comando, "incerto", (object?)pedido.IncertoEm ?? DBNull.Value);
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
