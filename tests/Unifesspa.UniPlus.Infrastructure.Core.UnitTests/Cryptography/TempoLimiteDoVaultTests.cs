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

    // Onde se espera também uma resposta do Vault, que em máquina carregada pode passar do limite curto.
    private static readonly TimeSpan TempoLimiteComResposta = TimeSpan.FromSeconds(2);

    // Até onde o prazo dobra quando os pedidos não chegam ao Vault a tempo (2, 4, 8 e 16 segundos).
    private static readonly TimeSpan MaiorPrazoTentado = TimeSpan.FromSeconds(16);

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
        await using OperacoesRetidas retidas = await FalharComTodasRetidasAsync(servico, quantidade: 1);

        retidas.TodasNoVault.Should().BeTrue();
        retidas.Falhas.Should().ContainSingle().Which.InnerException.Should().BeOfType<TaskCanceledException>();
        retidas.Cenario.Vault.Logins.Should().Be(1);
        retidas.Cenario.Vault.Operacoes.Should().Be(1);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task LoginEsgotadoNaoFicaGuardado_AOperacaoSeguinteFunciona(ServicoDoVault servico)
    {
        await using CifraLigadaAoVaultSimulado cenario = new(tempoLimite: TempoLimiteComResposta);
        cenario.Vault.Ligar();
        cenario.Vault.DemoraDoLogin = DemoraPreso;
        await FalhaDaCifraAsync(servico, cenario);
        cenario.Vault.DemoraDoLogin = TimeSpan.Zero;

        await cenario.OperarAsync(servico);

        cenario.Vault.Logins.Should().Be(2);
        cenario.Vault.Operacoes.Should().Be(1);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task OperacoesSimultaneasComLoginSemResposta_FalhamJuntasNoPrazo(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.DemoraDoLogin = DemoraPreso;

        Stopwatch relogio = Stopwatch.StartNew();
        Task<byte[]>[] operacoes = IniciarSimultaneas(servico, _cenario);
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
        await using OperacoesRetidas retidas = await FalharComTodasRetidasAsync(servico, Simultaneas);

        retidas.TodasNoVault.Should().BeTrue("as operações dividem o mesmo prazo, sem esperar a sua vez");
        retidas.Falhas.Should().HaveCount(Simultaneas).And.OnlyContain(falha => falha.InnerException is TaskCanceledException);
        retidas.Cenario.Vault.Logins.Should().Be(1);
    }

    [Fact]
    public async Task Registro_TrazOMotivoDeCadaFalhaSemSegredo()
    {
        await using CifraLigadaAoVaultSimulado cenario = new(tempoLimite: TempoLimiteComResposta);
        cenario.Vault.Ligar();
        cenario.Vault.ReterProximaOperacao();
        await FalhaDaCifraAsync(ServicoDoVault.Cifra, cenario);
        cenario.Vault.Liberar();
        cenario.Vault.StatusDaOperacao = 403;
        await FalhaDaCifraAsync(ServicoDoVault.Cifra, cenario);
        cenario.Vault.StatusDaOperacao = 503;
        await FalhaDaCifraAsync(ServicoDoVault.Cifra, cenario);

        string registro = string.Join('\n', cenario.Registro.Linhas);
        registro.Should().Contain(MotivoDaFalhaNoVault.SemRespostaNoPrazo)
            .And.Contain(MotivoDaFalhaNoVault.AusenteOuSemPermissao).And.Contain("falha HTTP 503");
        NaoTrazSegredo(registro, cenario.Vault.Endereco);
    }

    private static void NaoTrazSegredo(string texto, string enderecoDoVault) => texto
        .Should().NotContain(VaultSimulado.PrefixoDoToken)
        .And.NotContain(CifraLigadaAoVaultSimulado.Jwt)
        .And.NotContain(enderecoDoVault)
        .And.NotContain("AQID")
        .And.NotContain("vault:v1");

    // O prazo é real e corre no cliente: com a máquina atrasada, ele vence antes de o pedido chegar ao Vault, e não há o
    // que conferir. O cenário é refeito com o dobro do prazo até todos os pedidos estarem no Vault sem nenhum ter
    // desistido. Operações feitas em fila não chegam a isso: a segunda só sai depois de a primeira desistir.
    private static async Task<OperacoesRetidas> FalharComTodasRetidasAsync(ServicoDoVault servico, int quantidade)
    {
        TimeSpan prazo = TempoLimiteComResposta;
        OperacoesRetidas tentativa = await ReterEAguardarAsync(servico, quantidade, prazo);
        while (!tentativa.TodasNoVault && prazo < MaiorPrazoTentado)
        {
            await tentativa.DisposeAsync();
            prazo *= 2;
            tentativa = await ReterEAguardarAsync(servico, quantidade, prazo);
        }

        return tentativa;
    }

    private static async Task<OperacoesRetidas> ReterEAguardarAsync(ServicoDoVault servico, int quantidade, TimeSpan prazo)
    {
        CifraLigadaAoVaultSimulado cenario = new(tempoLimite: prazo);
        cenario.Vault.Ligar();
        cenario.Vault.ReterProximasOperacoes(quantidade);
        Task<byte[]>[] operacoes = IniciarSimultaneas(servico, cenario, quantidade);
        Task chegada = cenario.Vault.OperacaoRetida;
        await Task.WhenAny([chegada, .. operacoes]);
        bool todasNoVault = chegada.IsCompletedSuccessfully && !operacoes.Any(static operacao => operacao.IsCompleted);
        return new(cenario, todasNoVault, todasNoVault ? await Task.WhenAll(operacoes.Select(FalhaDe)) : []);
    }

    private static Task<byte[]>[] IniciarSimultaneas(
        ServicoDoVault servico, CifraLigadaAoVaultSimulado cenario, int quantidade = Simultaneas)
    {
        TaskCompletionSource largada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<byte[]>[] operacoes = [.. Enumerable.Range(0, quantidade).Select(_ => Task.Run(async () =>
        {
            await largada.Task;
            return await cenario.OperarAsync(servico);
        }))];
        largada.SetResult();
        return operacoes;
    }

    private static async Task<EncryptionFailureException> FalhaDe(Task<byte[]> operacao)
    {
        Func<Task> tarefa = () => operacao;

        return (await tarefa.Should().ThrowAsync<EncryptionFailureException>()).Which;
    }

    private async Task<EncryptionFailureException> FalhaDaCifraAsync(
        ServicoDoVault servico, CifraLigadaAoVaultSimulado? cenario = null)
    {
        Func<Task> operacao = () => (cenario ?? _cenario).OperarAsync(servico);

        return (await operacao.Should().ThrowAsync<EncryptionFailureException>()).Which;
    }

    /// <summary>O resultado de reter operações até o prazo de cada uma vencer.</summary>
    /// <param name="Cenario">O cenário em que as operações rodaram.</param>
    /// <param name="TodasNoVault">Todas chegaram ao Vault sem que nenhuma tivesse terminado.</param>
    /// <param name="Falhas">A falha de cada operação; vazio quando nem todas chegaram a tempo.</param>
    private sealed record OperacoesRetidas(
        CifraLigadaAoVaultSimulado Cenario, bool TodasNoVault, EncryptionFailureException[] Falhas) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Cenario.DisposeAsync();
    }
}
