namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using System.Diagnostics;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>
/// Vault que aceita a conexão mas não responde no prazo: cada chamada ao Vault termina no tempo
/// limite, sem repetir a operação, e o login esgotado não fica guardado para a operação seguinte.
/// </summary>
public sealed class TempoLimiteDoVaultTests : IAsyncDisposable
{
    private const int Simultaneas = 20;

    // Folga larga em torno do prazo: o Vault simulado segura a resposta muito mais que o tempo limite.
    private static readonly TimeSpan TempoLimite = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan DemoraPreso = TimeSpan.FromSeconds(5);

    private readonly CifraLigadaAoVaultSimulado _cenario = new(tempoLimite: TempoLimite);

    private VaultSimulado Vault => _cenario.Vault;

    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task LoginSemResposta_FalhaComTempoEsgotadoENenhumaOperacao(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.DemoraDoLogin = DemoraPreso;

        EncryptionFailureException excecao = await FalhaDaCifraAsync(servico);

        excecao.InnerException.Should().BeOfType<TaskCanceledException>()
            .Which.InnerException.Should().BeOfType<TimeoutException>();
        Vault.Logins.Should().Be(1);
        Vault.Operacoes.Should().Be(0);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task OperacaoSemResposta_FalhaComUmaOperacaoESemRepetir(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.ReterProximaOperacao();

        EncryptionFailureException excecao = await FalhaDaCifraAsync(servico);

        excecao.InnerException.Should().BeOfType<TaskCanceledException>();
        Vault.Logins.Should().Be(1);
        Vault.Operacoes.Should().Be(1);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task LoginEsgotadoNaoFicaGuardado_AOperacaoSeguinteFunciona(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.DemoraDoLogin = DemoraPreso;
        await FalhaDaCifraAsync(servico);
        Vault.DemoraDoLogin = TimeSpan.Zero;

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(2);
        Vault.Operacoes.Should().Be(1);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task OperacoesSimultaneasComLoginSemResposta_FalhamJuntasNoPrazo(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.DemoraDoLogin = DemoraPreso;

        Stopwatch relogio = Stopwatch.StartNew();
        Task<byte[]>[] operacoes = IniciarSimultaneas(servico);
        EncryptionFailureException[] falhas = await Task.WhenAll(operacoes.Select(FalhaDe));
        relogio.Stop();

        falhas.Should().OnlyContain(falha => falha.InnerException is TaskCanceledException);
        Vault.Operacoes.Should().Be(0, "o login não respondeu no prazo; nenhuma operação chegou ao Vault");
        relogio.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task OperacoesSimultaneasDepoisDeUmSoLogin_FalhamJuntasNoPrazo(ServicoDoVault servico)
    {
        await using CifraLigadaAoVaultSimulado cenario = new(tempoLimite: TimeSpan.FromSeconds(2));
        cenario.Vault.Ligar();
        cenario.Vault.DemoraDoLogin = TimeSpan.Zero;
        cenario.Vault.ReterProximasOperacoes(Simultaneas);
        Stopwatch relogio = Stopwatch.StartNew();
        Task<byte[]>[] operacoes = IniciarSimultaneas(servico, cenario);
        // As 20 operações já aguardam; dividem o mesmo prazo único, sem esperar a sua vez.
        await cenario.Vault.OperacaoRetida;
        EncryptionFailureException[] falhas = await Task.WhenAll(operacoes.Select(FalhaDe));
        relogio.Stop();

        falhas.Should().OnlyContain(falha => falha.InnerException is TaskCanceledException);
        cenario.Vault.Logins.Should().Be(1);
        relogio.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task Registro_TrazOMotivoDeCadaFalhaSemSegredo()
    {
        Vault.Ligar();
        Vault.ReterProximaOperacao();
        await FalhaDaCifraAsync(ServicoDoVault.Cifra);
        Vault.Liberar();
        Vault.StatusDaOperacao = 403;
        await FalhaDaCifraAsync(ServicoDoVault.Cifra);
        Vault.StatusDaOperacao = 503;
        await FalhaDaCifraAsync(ServicoDoVault.Cifra);

        string registro = string.Join('\n', _cenario.Registro.Linhas);
        registro.Should().Contain(MotivoDaFalhaNoVault.SemRespostaNoPrazo);
        registro.Should().Contain(MotivoDaFalhaNoVault.AusenteOuSemPermissao);
        registro.Should().Contain("falha HTTP 503");
        NaoTrazSegredo(registro);
    }

    private void NaoTrazSegredo(string texto) => texto
        .Should().NotContain(VaultSimulado.PrefixoDoToken)
        .And.NotContain(CifraLigadaAoVaultSimulado.Jwt)
        .And.NotContain(Vault.Endereco)
        .And.NotContain("AQID")
        .And.NotContain("vault:v1");

    private Task<byte[]>[] IniciarSimultaneas(ServicoDoVault servico, CifraLigadaAoVaultSimulado? cenario = null)
    {
        TaskCompletionSource largada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<byte[]>[] operacoes = [.. Enumerable.Range(0, Simultaneas).Select(_ => Task.Run(async () =>
        {
            await largada.Task;
            return await (cenario ?? _cenario).OperarAsync(servico);
        }))];
        largada.SetResult();
        return operacoes;
    }

    private static async Task<EncryptionFailureException> FalhaDe(Task<byte[]> operacao)
    {
        Func<Task> tarefa = () => operacao;

        return (await tarefa.Should().ThrowAsync<EncryptionFailureException>()).Which;
    }

    private async Task<EncryptionFailureException> FalhaDaCifraAsync(ServicoDoVault servico)
    {
        Func<Task> operacao = () => _cenario.OperarAsync(servico);

        return (await operacao.Should().ThrowAsync<EncryptionFailureException>()).Which;
    }
}
