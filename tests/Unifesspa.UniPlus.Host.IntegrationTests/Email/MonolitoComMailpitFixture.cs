namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Data.Common;

using DotNet.Testcontainers.Containers;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Monólito com Postgres e um Mailpit efêmeros: o relay de e-mail do host aponta para o contêiner de
/// captura, e a API HTTP dele é o que os testes consultam para ver a mensagem aceita pelo servidor de teste.
/// </summary>
public sealed class MonolitoComMailpitFixture : MonolitoPostgresFixtureBase<MonolitoComMailpitApiFactory>
{
    private readonly IContainer _mailpit = MailpitDeTeste.Criar();

    public Uri ApiDoMailpit => new($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(MailpitDeTeste.PortaHttp)}");

    protected override Task IniciarDependenciasAsync() => _mailpit.StartAsync();

    protected override async Task EncerrarDependenciasAsync()
    {
        try
        {
            await _mailpit.StopAsync().ConfigureAwait(false);
        }
        finally
        {
            await _mailpit.DisposeAsync().ConfigureAwait(false);
        }
    }

    protected override MonolitoComMailpitApiFactory CreateFactory(string connectionString) =>
        new(connectionString, _mailpit.Hostname, _mailpit.GetMappedPublicPort(MailpitDeTeste.PortaSmtp));
}

public sealed class MonolitoComMailpitApiFactory : MonolitoApiFactory
{
    internal EmailsRegistradosDeTeste EmailsRegistrados { get; } = new();

    private readonly string _hostSmtp;
    private readonly int _portaSmtp;
    private int _falhas;
    private FalhaConfigurada? _proximaFalha;

    public MonolitoComMailpitApiFactory(string connectionString, string hostSmtp, int portaSmtp)
        : base(connectionString, wolverineEnabled: true)
    {
        _hostSmtp = hostSmtp;
        _portaSmtp = portaSmtp;
    }

    /// <summary>Segura no relay, antes do envio, as mensagens da finalidade dada, como um servidor de e-mail lento.</summary>
    internal RetencaoNoRelay? Retencao { get; set; }

    /// <summary>Quantas das próximas tentativas de entrega o relay deve recusar, como se estivesse fora do ar.</summary>
    public int FalhasPendentes
    {
        set => Volatile.Write(ref _falhas, value);
    }

    public void ConfigurarFalha(Exception excecao, bool depoisDoInicio) =>
        Interlocked.Exchange(ref _proximaFalha, new FalhaConfigurada(excecao, depoisDoInicio));

    public void LimparFalhaConfigurada() => Interlocked.Exchange(ref _proximaFalha, null);

    /// <summary>Falha no commit da transação do <c>UniPlusDbContext</c> que alterou uma entidade, depois do outbox.</summary>
    public FalhaNoCommitDaSolicitacao FalhaNoCommit { get; } = new();

    protected override IEnumerable<KeyValuePair<string, string?>> OverridesAdicionais() =>
    [
        new("Email:Smtp:Host", _hostSmtp),
        new("Email:Smtp:Porta", _portaSmtp.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        new("Email:Smtp:Seguranca", "Nenhuma"),
        new("Email:Smtp:Remetente", "nao-responda@uniplus.local"),
    ];

    private void RegistrarDecoradorDeEmail(IServiceCollection services)
    {
        services.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IRegistroDePedidosDeEmail>(sp =>
            new RegistroDeEmailsDeTeste(ActivatorUtilities.CreateInstance<RegistroDePedidosDeEmail>(sp),
                EmailsRegistrados)));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            RegistrarDecoradorDeEmail(services);
            services.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(FalhaNoCommit));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ITransporteDeEmail>(sp => new TransporteQueFalhaAntes(
                new SmtpTransporteDeEmail(
                    sp.GetRequiredService<IOptions<EmailSmtpOptions>>(),
                    sp.GetRequiredService<ILogger<SmtpTransporteDeEmail>>()),
                this)));
        });
    }

    // Limite inferior em zero: decremento cego deixaria o contador negativo e mascararia um próximo ajuste.
    private static bool ConsumirFalha(ref int falhas)
    {
        int atual;
        do
        {
            atual = Volatile.Read(ref falhas);
            if (atual <= 0)
            {
                return false;
            }
        }
        while (Interlocked.CompareExchange(ref falhas, atual - 1, atual) != atual);

        return true;
    }

    private sealed record FalhaConfigurada(Exception Excecao, bool DepoisDoInicio);

    private sealed class TransporteQueFalhaAntes(ITransporteDeEmail real, MonolitoComMailpitApiFactory fabrica) : ITransporteDeEmail
    {
        public async Task EnviarAsync(EnviarEmail mensagem, Func<Task> aoIniciarEnvio, Func<Task> aoAceitar, CancellationToken cancellationToken)
        {
            FalhaConfigurada? falha = Interlocked.Exchange(ref fabrica._proximaFalha, null);
            if (falha is not null)
            {
                if (falha.DepoisDoInicio) await aoIniciarEnvio();
                throw falha.Excecao;
            }
            if (ConsumirFalha(ref fabrica._falhas))
            {
                throw new InvalidOperationException("Relay indisponível (simulado).");
            }

            if (fabrica.Retencao is { } retencao) await retencao.EsperarAsync(mensagem.Finalidade, cancellationToken);

            await real.EnviarAsync(mensagem, aoIniciarEnvio, aoAceitar, cancellationToken);
        }
    }
}

internal sealed class RetencaoNoRelay(string finalidade)
{
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _retidas;

    public int Retidas => Volatile.Read(ref _retidas);

    public Task EsperarAsync(string finalidadeDaMensagem, CancellationToken cancellationToken)
    {
        if (!string.Equals(finalidadeDaMensagem, finalidade, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        Interlocked.Increment(ref _retidas);
        return _liberada.Task.WaitAsync(cancellationToken);
    }

    public void Liberar() => _liberada.TrySetResult();
}

/// <summary>
/// Faz a transação que alterou uma entidade falhar no commit, uma vez, quando armada. O Wolverine grava o envelope do aviso
/// no outbox depois que o handler retorna e antes do commit, na mesma transação; por isso a falha é lançada no commit, e
/// antes de lançar ela conta, na mesma conexão e transação, os envelopes de e-mail já gravados.
/// </summary>
public sealed class FalhaNoCommitDaSolicitacao : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private int _armada;
    private int _disparos;
    private int _envelopesNaTransacao;
    private bool _alterouEntidade;

    /// <summary>Quantas vezes a falha foi disparada.</summary>
    public int Disparos => Volatile.Read(ref _disparos);

    /// <summary>Envelopes de e-mail visíveis na transação no instante da falha: a prova de que o aviso entrou nela.</summary>
    public int EnvelopesNaTransacao => Volatile.Read(ref _envelopesNaTransacao);

    /// <summary>Arma a falha para o próximo commit de uma transação que alterou uma entidade existente.</summary>
    public void Armar() => Volatile.Write(ref _armada, 1);

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context!.ChangeTracker.Entries().Any(static e => e.State is Microsoft.EntityFrameworkCore.EntityState.Modified))
        {
            _alterouEntidade = true;
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    async ValueTask<InterceptionResult> IDbTransactionInterceptor.TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if (_alterouEntidade && Interlocked.CompareExchange(ref _armada, 0, 1) == 1)
        {
            Volatile.Write(ref _envelopesNaTransacao, await ContarEnvelopesDeEmailAsync(transaction, cancellationToken));
            Interlocked.Increment(ref _disparos);
            _alterouEntidade = false;

            throw new InvalidOperationException("Falha no commit (simulada).");
        }

        return result;
    }

    private static async Task<int> ContarEnvelopesDeEmailAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using DbCommand contagem = transaction.Connection!.CreateCommand();
        contagem.Transaction = transaction;
        contagem.CommandText = "SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes WHERE message_type ILIKE '%email%'";
        return Convert.ToInt32(await contagem.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
    }
}
