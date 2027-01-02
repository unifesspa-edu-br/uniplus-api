namespace Unifesspa.UniPlus.Verificador.UnitTests.Pdf;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Pdf;

public sealed class ProcessoDeLeituraTests : IDisposable
{
    private static readonly TimeSpan PrazoFolgado = TimeSpan.FromSeconds(30);

    private readonly string _diretorio = Directory.CreateTempSubdirectory("processo-de-leitura-").FullName;
    private readonly ProcessoDeLeitura _leitura = new("/bin/sh", "-c");

    public void Dispose()
    {
        _leitura.Dispose();
        Directory.Delete(_diretorio, recursive: true);
    }

    [Theory(DisplayName = "O código de resposta do filho é devolvido")]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(99)]
    public async Task Executar_CodigoDeResposta_Devolve(int codigo) =>
        (await Executar($"exit {codigo}")).Should().Be(codigo);

    [Theory(DisplayName = "O filho interrompido por sinal conta como leitura não concluída")]
    [InlineData("ABRT")]
    [InlineData("SEGV")]
    [InlineData("XCPU")]
    public async Task Executar_FilhoInterrompido_DevolveNulo(string sinal) =>
        (await Executar($"kill -{sinal} $$")).Should().BeNull();

    [Theory(DisplayName = "Código que não é resposta nem interrupção lança, e a leitura seguinte funciona")]
    [InlineData("exit 0")]
    [InlineData("exit 1")]
    [InlineData("exit 9")]
    [InlineData("exit 100")]
    [InlineData("exit 127")]
    [InlineData("kill -KILL $$")]
    public async Task Executar_CodigoInesperado_LancaELiberaAProxima(string comando)
    {
        await FluentActions.Awaiting(() => Executar(comando)).Should().ThrowAsync<InvalidOperationException>();

        (await Executar("exit 10")).Should().Be(10);
    }

    [Fact(DisplayName = "Programa ausente lança, sem virar resposta")]
    public async Task Executar_ProgramaAusente_Lanca()
    {
        using ProcessoDeLeitura semPrograma = new(Path.Join(_diretorio, "programa-ausente"));

        await FluentActions.Awaiting(() => semPrograma.ExecutarAsync([], PrazoFolgado, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "Passado o prazo, a leitura não é concluída e nenhum processo fica vivo")]
    public async Task Executar_PrazoEsgotado_DevolveNuloEEncerraOFilho()
    {
        string espera = EsperaIdentificavel();

        int? codigo = await _leitura.ExecutarAsync([$"{espera}; exit 10"], TimeSpan.FromSeconds(1), CancellationToken.None).WaitAsync(PrazoFolgado);

        codigo.Should().BeNull();
        await ConferirQueNenhumFicouVivo(espera);
    }

    [Fact(DisplayName = "O cancelamento se propaga, encerra o filho e libera a leitura seguinte")]
    public async Task Executar_Cancelada_PropagaEEncerraOFilho()
    {
        string espera = EsperaIdentificavel();
        using CancellationTokenSource cancelamento = new();
        Task<int?> leitura = _leitura.ExecutarAsync([$"{espera}; exit 10"], PrazoFolgado, cancelamento.Token);
        await EsperarAte(() => ProcessosCom(espera).Count > 0);

        await cancelamento.CancelAsync();

        await FluentActions.Awaiting(() => leitura.WaitAsync(PrazoFolgado)).Should().ThrowAsync<OperationCanceledException>();
        await ConferirQueNenhumFicouVivo(espera);
        (await Executar("exit 10")).Should().Be(10);
    }

    [Fact(DisplayName = "A segunda leitura só começa depois da primeira, e a espera não gasta o prazo dela")]
    public async Task Executar_DuasLeituras_UmaPorVez()
    {
        (string iniciou, string liberada, string terminou) = (Arquivo("iniciou"), Arquivo("liberada"), Arquivo("terminou"));
        Task<int?> primeira = Executar($": > {iniciou}; until [ -e {liberada} ]; do sleep 0.05; done; : > {terminou}; exit 10");
        await EsperarAte(() => File.Exists(iniciou));
        TimeSpan prazoDaSegunda = TimeSpan.FromSeconds(2);

        Task<int?> segunda = _leitura.ExecutarAsync([$"[ -e {terminou} ] && exit 10; exit 11"], prazoDaSegunda, CancellationToken.None);
        await Task.Delay(prazoDaSegunda + TimeSpan.FromMilliseconds(500));
        await File.WriteAllTextAsync(liberada, string.Empty);

        (await Task.WhenAll(primeira, segunda)).Should().Equal(10, 10);
    }

    [Fact(DisplayName = "O filho não recebe as variáveis de ambiente do serviço")]
    public async Task Executar_VariavelDoServico_NaoChegaAoFilho()
    {
        string variavel = $"VARIAVEL_DO_SERVICO_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(variavel, "valor");
        try
        {
            (await Executar($"[ -z \"${variavel}\" ] && exit 10; exit 11")).Should().Be(10);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variavel, null);
        }
    }

    [Theory(DisplayName = "Os limites de memória, despejo, processador e diagnóstico chegam ao filho")]
    [InlineData("[ \"$DOTNET_GCHeapHardLimit\" = 10000000 ]")]
    [InlineData("[ \"$DOTNET_EnableDiagnostics\" = 0 ]")]
    [InlineData("grep -Eq '^Max core file size +(1 +1|0 +0) ' /proc/self/limits")]
    [InlineData("grep -Eq '^Max cpu time +15 +16 ' /proc/self/limits")]
    public async Task Executar_Limites_ChegamAoFilho(string conferencia) =>
        (await Executar($"{conferencia} && exit 10; exit 11")).Should().Be(10);

    [Fact(DisplayName = "Saídas longas do filho são descartadas sem prendê-lo")]
    public async Task Executar_SaidasLongas_NaoPrendemOFilho() =>
        (await Executar("head -c 1000000 /dev/zero; head -c 1000000 /dev/zero >&2; exit 10")).Should().Be(10);

    [Theory(DisplayName = "O despejo é limitado a 1 byte, ou fica em zero onde o servidor já o impõe")]
    [InlineData("unlimited            unlimited", "--core=1:1")]
    [InlineData("0                    unlimited", "--core=1:1")]
    [InlineData("1                    1        ", "--core=1:1")]
    [InlineData("0                    0        ", "--core=0:0")]
    public void LimiteDeDespejo_SegueOMaximoDoServidor(string valores, string esperado) =>
        ProcessoDeLeitura.LimiteDeDespejo(
        [
            "Limit                     Soft Limit           Hard Limit           Units     ",
            "Max cpu time              unlimited            unlimited            seconds   ",
            $"Max core file size        {valores}            bytes     ",
        ]).Should().Be(esperado);

    private Task<int?> Executar(string comando) =>
        _leitura.ExecutarAsync([comando], PrazoFolgado, CancellationToken.None).WaitAsync(PrazoFolgado * 2);

    private string Arquivo(string nome) => Path.Join(_diretorio, nome);

    // A fração identifica, na lista de processos, tanto o shell quanto o comando de espera que ele inicia.
    private static string EsperaIdentificavel() =>
        string.Create(CultureInfo.InvariantCulture, $"sleep 60.{RandomNumberGenerator.GetInt32(100_000_000, int.MaxValue)}");

    private static List<string> ProcessosCom(string comando) =>
        [.. Directory.EnumerateDirectories("/proc").Where(static d => char.IsAsciiDigit(Path.GetFileName(d)[0])).Select(LinhaDeComando).Where(linha => linha.Contains(comando, StringComparison.Ordinal))];

    private static string LinhaDeComando(string processo)
    {
        try
        {
            return Encoding.UTF8.GetString(File.ReadAllBytes(Path.Join(processo, "cmdline"))).Replace('\0', ' ');
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // O processo terminou entre a listagem e a leitura.
            return string.Empty;
        }
    }

    // O comando de espera é filho do shell: já encerrado, ainda pode aparecer na lista por um instante. O limite é menor
    // que a duração dele, para que o fim natural não conte como encerramento.
    private static async Task ConferirQueNenhumFicouVivo(string comando)
    {
        try
        {
            await EsperarAte(() => ProcessosCom(comando).Count == 0);
        }
        catch (OperationCanceledException)
        {
            ProcessosCom(comando).Should().BeEmpty("o processo de leitura encerra também o que ele iniciou");
        }
    }

    private static async Task EsperarAte(Func<bool> condicao)
    {
        using CancellationTokenSource limite = new(PrazoFolgado);
        while (!condicao())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limite.Token);
        }
    }
}
