namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using Microsoft.Extensions.Logging;

using VaultSharp;
using VaultSharp.Core;
using VaultSharp.V1.AuthMethods;
using VaultSharp.V1.AuthMethods.Kubernetes;
using VaultSharp.V1.AuthMethods.Token;

/// <summary>
/// Conexão com o Vault e retry de autenticação compartilhados entre os provedores Vault da
/// cifra em repouso e do índice cego — o ciclo de vida do cliente e o retry em 403 (JWT
/// rotacionado) não dependem de qual operação do transit engine é chamada por cima.
/// O cliente cujo login falhou é trocado na operação seguinte, sem reiniciar a aplicação.
/// </summary>
internal abstract partial class VaultConnectedCryptographyServiceBase : IDisposable
{
    private readonly string _vaultAddress;
    private readonly string _jwtPath;
    private readonly string? _role;
    private readonly string? _vaultToken;
    private readonly bool _useKubernetesAuth;
    private readonly TimeSpan? _tempoLimite;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private volatile ClienteDoVault? _cliente;

    /// <param name="opts">Endereço e credencial do Vault.</param>
    /// <param name="tempoLimite">Tempo limite de cada chamada ao Vault; sem ele, vale o das opções.</param>
    protected VaultConnectedCryptographyServiceBase(EncryptionOptions opts, TimeSpan? tempoLimite = null)
    {
        ArgumentNullException.ThrowIfNull(opts);
        _vaultAddress = ExigirEndereco(opts.VaultAddress);
        _useKubernetesAuth = UsaKubernetes(opts);

        _jwtPath = opts.KubernetesJwtPath;
        _role = opts.KubernetesRole;
        _vaultToken = opts.VaultToken;
        _tempoLimite = tempoLimite ?? opts.TempoLimiteDaChamadaAoVault;

        _cliente = CreateVaultClient();
    }

    public void Dispose() => _refreshLock.Dispose();

    /// <summary>
    /// Executa <paramref name="operation"/> com retry automático quando o Vault retorna 403.
    /// O retry relê o JWT do disco, garantindo que tokens K8s rotacionados sejam absorvidos
    /// sem restart. <paramref name="onAuthRefresh"/> loga o evento com o contexto (nome da
    /// chave) de quem chamou — este tipo não conhece qual operação está sendo repetida.
    /// </summary>
    protected async Task<T> ExecuteWithAuthRetryAsync<T>(Func<VaultClient, Task<T>> operation, Action onAuthRefresh)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(onAuthRefresh);
        ClienteDoVault cliente = await ObterClienteAsync().ConfigureAwait(false);
        try
        {
            return await cliente.ExecutarAsync(operation).ConfigureAwait(false);
        }
        catch (VaultApiException vex) when (vex.StatusCode == 403)
        {
            onAuthRefresh();
            Interlocked.CompareExchange(ref _cliente, null, cliente);
            ClienteDoVault novo = await ObterClienteAsync().ConfigureAwait(false);
            return await novo.ExecutarAsync(operation).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Executa uma operação de cifra com o retry de 403 da base e registra a falha com o motivo,
    /// sem endereço, token nem mensagem do Vault; quem chamou recebe <see cref="EncryptionFailureException"/>.
    /// </summary>
    protected async Task<T> ExecutarOperacaoDeCifraAsync<T>(ILogger logger, string keyName, Func<VaultClient, Task<T>> operacao)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(operacao);
        try
        {
            return await ExecuteWithAuthRetryAsync(operacao, () => LogRefreshDeAutorizacao(logger, keyName)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not EncryptionFailureException)
        {
            LogFalhaDaOperacaoDeCifra(logger, keyName, MotivoDaFalhaNoVault.Motivo(ex));
            throw new EncryptionFailureException(keyName, ex);
        }
    }

    private static string ExigirEndereco(string? vaultAddress) => string.IsNullOrWhiteSpace(vaultAddress)
        ? throw new InvalidOperationException("UniPlus:Encryption:VaultAddress é obrigatório quando Provider = 'vault'.")
        : vaultAddress;

    private static bool UsaKubernetes(EncryptionOptions opts)
    {
        bool hasRole = !string.IsNullOrWhiteSpace(opts.KubernetesRole);
        bool hasToken = !string.IsNullOrWhiteSpace(opts.VaultToken);
        RecusarRoleComToken(hasRole, hasToken);
        ExigirRoleOuToken(hasRole, hasToken);
        return hasRole;
    }

    // EncryptionOptionsValidator já enforça exatamente um dos dois quando Provider=vault.
    // Esta guarda e a de ExigirRoleOuToken cobrem o fluxo de testes que instancia o serviço
    // diretamente (sem passar pelo validator), tornando a violação explícita em vez
    // de um NullReferenceException mais adiante em CreateVaultClient.
    private static void RecusarRoleComToken(bool hasRole, bool hasToken)
    {
        if (hasRole && hasToken)
        {
            throw new InvalidOperationException(
                "UniPlus:Encryption: KubernetesRole e VaultToken são mutuamente exclusivos quando Provider = 'vault'. " +
                "Em produção use KubernetesRole; em testes/dev use VaultToken. " +
                "Ver EncryptionOptionsValidator e docs/guia-config-cifragem.md.");
        }
    }

    private static void ExigirRoleOuToken(bool hasRole, bool hasToken)
    {
        if (!hasRole && !hasToken)
        {
            throw new InvalidOperationException(
                "UniPlus:Encryption: nem KubernetesRole nem VaultToken estão definidos quando Provider = 'vault'. " +
                "Configure UNIPLUS__ENCRYPTION__KUBERNETESROLE (produção) ou UNIPLUS__ENCRYPTION__VAULTTOKEN (testes/dev). " +
                "Ver EncryptionOptionsValidator e docs/guia-config-cifragem.md.");
        }
    }

    private ClienteDoVault CreateVaultClient()
    {
        // O auth method é determinado pela configuração validada (EncryptionOptionsValidator
        // garante exatamente um entre KubernetesRole e VaultToken). Sem heurística de
        // File.Exists: se a config disser "K8s" mas o JWT não estiver disponível em disco,
        // falha-se com mensagem específica em vez de cair silenciosamente para token estático.
        IAuthMethodInfo authMethod = _useKubernetesAuth
            ? new KubernetesAuthMethodInfo(_role, ReadJwtOrThrow())
            : new TokenAuthMethodInfo(_vaultToken!);

        VaultClient vault = new(new VaultClientSettings(_vaultAddress, authMethod) { VaultServiceTimeout = _tempoLimite });
        return new ClienteDoVault(vault, _useKubernetesAuth ? vault.V1.Auth.PerformImmediateLogin : () => Task.CompletedTask);
    }

    private string ReadJwtOrThrow()
    {
        ExigirArquivoDoJwt();
        string content = File.ReadAllText(_jwtPath);
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException(
                $"JWT do ServiceAccount em '{_jwtPath}' está vazio. " +
                "O kubelet costuma re-popular o token automaticamente; verificar logs do pod e " +
                "o estado do volume projetado do ServiceAccount.");
        }

        return content;
    }

    private void ExigirArquivoDoJwt()
    {
        if (string.IsNullOrWhiteSpace(_jwtPath))
        {
            throw new InvalidOperationException(
                "UniPlus:Encryption:KubernetesJwtPath está vazio. Configure o path do JWT do " +
                "ServiceAccount (default: /var/run/secrets/kubernetes.io/serviceaccount/token).");
        }

        if (!File.Exists(_jwtPath))
        {
            throw new InvalidOperationException(
                $"JWT do ServiceAccount não encontrado em '{_jwtPath}'. " +
                "Verifique se o ServiceAccount está montado no Pod (automountServiceAccountToken=true) " +
                "e se o caminho UniPlus:Encryption:KubernetesJwtPath corresponde ao volume do token.");
        }
    }

    private async Task<ClienteDoVault> ObterClienteAsync()
    {
        if (_cliente is { LoginFalhou: false } atual)
        {
            return atual;
        }

        await _refreshLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return _cliente is { LoginFalhou: false } renovado ? renovado : _cliente = CreateVaultClient();
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Vault retornou 403 para chave '{KeyName}'; recriando cliente com JWT atualizado e repetindo")]
    private static partial void LogRefreshDeAutorizacao(ILogger logger, string keyName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Operação de cifra no Vault falhou para a chave '{KeyName}': {Motivo}")]
    private static partial void LogFalhaDaOperacaoDeCifra(ILogger logger, string keyName, string motivo);
}
