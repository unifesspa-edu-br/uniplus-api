namespace Unifesspa.UniPlus.Verificador.Pdf;

using System.Diagnostics;

/// <summary>
/// Lê o PDF enviado num processo filho do mesmo executável, com limite de memória e prazo, um por vez (ADR-0146,
/// Emenda 3). O filho não recebe as credenciais do serviço e responde só pelo código de saída.
/// </summary>
public sealed class ProcessoDeLeitura : IDisposable
{
    // Abaixo desta faixa o filho avisa que não conseguiu trabalhar; acima dela ficam os códigos do prlimit, do .NET e
    // dos sinais.
    private const int PrimeiroCodigoDeResposta = 10;
    private const int UltimoCodigoDeResposta = 99;

    // 128 mais o número do sinal que interrompeu o filho: SIGABRT, SIGSEGV e SIGXCPU.
    private static readonly int[] CodigosDeInterrupcao = [134, 139, 152];

    // Encerra o filho que ficar sem o pai. O segundo valor é maior para o fim ser por SIGXCPU, e não por SIGKILL, que
    // não se distingue de falha da instalação.
    private const string LimiteDeProcessador = "--cpu=15:16";

    private readonly SemaphoreSlim _umPorVez = new(1);
    private readonly string _programa;
    private readonly string[] _primeirosArgumentos;

    public ProcessoDeLeitura()
        : this("dotnet", typeof(ProcessoDeLeitura).Assembly.Location)
    {
    }

    internal ProcessoDeLeitura(string programa, params string[] primeirosArgumentos)
    {
        _programa = programa;
        _primeirosArgumentos = primeirosArgumentos;
    }

    /// <summary>
    /// Executa o filho e devolve o código da resposta, ou nulo se a leitura não terminou no prazo ou foi interrompida.
    /// O prazo conta a partir do início do filho, sem a espera pelo anterior.
    /// </summary>
    /// <exception cref="InvalidOperationException">O filho terminou com um código que não é resposta.</exception>
    public async Task<int?> ExecutarAsync(IReadOnlyCollection<string> argumentos, TimeSpan prazo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(argumentos);

        await _umPorVez.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ExecutarFilhoAsync(argumentos, prazo, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _umPorVez.Release();
        }
    }

    /// <summary>
    /// O despejo de 1 byte impede que a queda grave o documento em disco, mesmo quando o servidor repassa o despejo a um
    /// programa, caso que o limite zero não cobre. Onde o servidor já impõe zero, nenhum processo consegue aumentá-lo.
    /// </summary>
    internal static string LimiteDeDespejo(IEnumerable<string> limitesDoServico)
    {
        const string nome = "Max core file size";
        string valores = limitesDoServico.Single(linha => linha.StartsWith(nome, StringComparison.Ordinal))[nome.Length..];
        string maximo = valores.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1];
        return maximo == "0" ? "--core=0:0" : "--core=1:1";
    }

    public void Dispose() => _umPorVez.Dispose();

    private async Task<int?> ExecutarFilhoAsync(IReadOnlyCollection<string> argumentos, TimeSpan prazo, CancellationToken cancellationToken)
    {
        using Process filho = Process.Start(Inicio(argumentos))
            ?? throw new InvalidOperationException("O processo de leitura não foi iniciado.");
        try
        {
            return await TerminouNoPrazoAsync(filho, prazo, cancellationToken).ConfigureAwait(false) ? Resposta(filho.ExitCode) : null;
        }
        finally
        {
            await EncerrarAsync(filho).ConfigureAwait(false);
        }
    }

    private ProcessStartInfo Inicio(IReadOnlyCollection<string> argumentos)
    {
        ProcessStartInfo inicio = new("prlimit", [LimiteDeDespejo(File.ReadLines("/proc/self/limits")), LimiteDeProcessador, _programa, .. _primeirosArgumentos, .. argumentos])
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        DefinirAmbiente(inicio.Environment);
        return inicio;
    }

    private static void DefinirAmbiente(IDictionary<string, string?> ambiente)
    {
        ambiente.Clear();
        ambiente["PATH"] = Environment.GetEnvironmentVariable("PATH");
        // Em hexadecimal: 256 MiB.
        ambiente["DOTNET_GCHeapHardLimit"] = "10000000";
        // O diagnóstico do .NET grava em disco, e o sistema de arquivos do serviço é só de leitura.
        ambiente["DOTNET_EnableDiagnostics"] = "0";
    }

    private static async Task<bool> TerminouNoPrazoAsync(Process filho, TimeSpan prazo, CancellationToken cancellationToken)
    {
        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(prazo);
        try
        {
            await EsperarDescartandoAsSaidasAsync(filho, limite.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    // As saídas são lidas para o filho não parar com elas cheias, e descartadas porque a mensagem de falha pode repetir
    // trecho do documento.
    private static Task EsperarDescartandoAsSaidasAsync(Process filho, CancellationToken cancellationToken) =>
        Task.WhenAll(
            filho.StandardOutput.BaseStream.CopyToAsync(Stream.Null, cancellationToken),
            filho.StandardError.BaseStream.CopyToAsync(Stream.Null, cancellationToken),
            filho.WaitForExitAsync(cancellationToken));

    // Sem cancelamento: o filho encerrado termina logo, e nenhum pode ficar vivo depois da leitura.
    private static async Task EncerrarAsync(Process filho)
    {
        filho.Kill(entireProcessTree: true);
        await filho.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private static int? Resposta(int codigo) =>
        codigo switch
        {
            >= PrimeiroCodigoDeResposta and <= UltimoCodigoDeResposta => codigo,
            _ when CodigosDeInterrupcao.Contains(codigo) => null,
            _ => throw new InvalidOperationException($"O processo de leitura terminou com o código inesperado {codigo}."),
        };
}
