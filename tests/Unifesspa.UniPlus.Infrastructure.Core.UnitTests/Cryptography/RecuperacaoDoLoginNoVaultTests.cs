namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>
/// Login que falha não fica guardado: a operação seguinte faz um login novo, sem reiniciar a aplicação.
/// </summary>
public sealed class RecuperacaoDoLoginNoVaultTests : IAsyncDisposable
{
    private const int Simultaneas = 20;

    // Nenhum teste daqui confere o prazo, e alguns retêm uma operação enquanto fazem outras.
    private readonly CifraLigadaAoVaultSimulado _cenario = new(tempoLimite: CifraLigadaAoVaultSimulado.MaiorTempoLimiteAceito);

    private VaultSimulado Vault => _cenario.Vault;

    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task ConexaoRecusadaNoPrimeiroUso_VoltaNaOperacaoSeguinteAoRetornoDoVault(ServicoDoVault servico)
    {
        await FalhaDaCifraAsync(servico);
        Vault.Ligar();

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(1);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task VaultSeladoNoPrimeiroLogin_VoltaNaOperacaoSeguinteAAbertura(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.StatusDoLogin = 503;
        await FalhaDaCifraAsync(servico);
        Vault.StatusDoLogin = 200;

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(2);
        Vault.Operacoes.Should().Be(1);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task LoginRecusadoCom403_TentaDuasVezesEVoltaQuandoAceito(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.StatusDoLogin = 403;
        await FalhaDaCifraAsync(servico);
        Vault.Logins.Should().Be(2);
        Vault.StatusDoLogin = 200;

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(3);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task TokenVencidoComVaultSeladoNoNovoLogin_VoltaNaOperacaoSeguinteAAbertura(ServicoDoVault servico)
    {
        Vault.Ligar();
        await _cenario.OperarAsync(servico);
        Vault.VencerToken();
        Vault.StatusDoLogin = 503;
        await FalhaDaCifraAsync(servico);
        Vault.StatusDoLogin = 200;

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(3);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task TokenVencido_FazUmLoginNovoERepeteAOperacaoUmaVez(ServicoDoVault servico)
    {
        Vault.Ligar();
        await _cenario.OperarAsync(servico);
        Vault.VencerToken();

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(2);
        Vault.Operacoes.Should().Be(3);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra, 503, 1)]
    [InlineData(ServicoDoVault.Cifra, 403, 2)]
    [InlineData(ServicoDoVault.Indice, 503, 1)]
    [InlineData(ServicoDoVault.Indice, 403, 2)]
    public async Task VaultForaDoAr_CadaOperacaoFazNumeroLimitadoDeLogins(ServicoDoVault servico, int status, int loginsPorOperacao)
    {
        Vault.Ligar();
        Vault.StatusDoLogin = status;

        await FalhaDaCifraAsync(servico);
        await FalhaDaCifraAsync(servico);
        await FalhaDaCifraAsync(servico);

        Vault.Logins.Should().Be(3 * loginsPorOperacao);
        Vault.Operacoes.Should().Be(0);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task FalhaDaOperacaoQueNaoEDeLogin_NaoFazLoginNovo(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.StatusDaOperacao = 400;
        await FalhaDaCifraAsync(servico);
        Vault.StatusDaOperacao = 200;

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(1);
        Vault.Operacoes.Should().Be(2);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task OperacoesSimultaneasDepoisDaVolta_DividemUmSoLogin(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.StatusDoLogin = 503;
        await FalhaDaCifraAsync(servico);
        Vault.StatusDoLogin = 200;
        Vault.DemoraDoLogin = TimeSpan.FromMilliseconds(200);

        await Task.WhenAll(IniciarSimultaneas(servico));

        Vault.Logins.Should().Be(2);
        Vault.Operacoes.Should().Be(Simultaneas);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task OperacoesSimultaneasNoPrimeiroUso_DividemUmSoLogin(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.DemoraDoLogin = TimeSpan.FromMilliseconds(200);

        await Task.WhenAll(IniciarSimultaneas(servico));

        Vault.Logins.Should().Be(1);
        Vault.Operacoes.Should().Be(Simultaneas);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task MesmoTokenRecusadoEmOperacoesSimultaneas_FazUmSoLoginNovo(ServicoDoVault servico)
    {
        Vault.Ligar();
        await _cenario.OperarAsync(servico);
        Vault.ReterProximasOperacoes(Simultaneas);
        Task<byte[]>[] operacoes = IniciarSimultaneas(servico);
        await Vault.OperacaoRetida;
        Vault.VencerTokensEmitidos();
        Vault.Liberar();

        await Task.WhenAll(operacoes);

        Vault.Logins.Should().Be(2);
        Vault.Operacoes.Should().Be(1 + (2 * Simultaneas));
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task TokenRecusadoDepoisDeOutraOperacaoRenovar_UsaOLoginJaRenovado(ServicoDoVault servico)
    {
        Vault.Ligar();
        await _cenario.OperarAsync(servico);
        Vault.ReterProximaOperacao();
        Task<byte[]> atrasada = _cenario.OperarAsync(servico);
        await Vault.OperacaoRetida;
        Vault.VencerTokensEmitidos();
        await _cenario.OperarAsync(servico);
        Vault.Liberar();

        await atrasada;

        Vault.Logins.Should().Be(2);
        Vault.Operacoes.Should().Be(5);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task JwtAusenteDepoisDoVaultSelado_VoltaQuandoOArquivoReaparece(ServicoDoVault servico)
    {
        Vault.Ligar();
        Vault.StatusDoLogin = 503;
        await FalhaDaCifraAsync(servico);
        Vault.StatusDoLogin = 200;
        _cenario.ApagarJwt();
        await FalhaDaCifraAsync(servico);
        _cenario.DevolverJwt();

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(2);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task JwtAusenteDepoisDoTokenVencido_VoltaQuandoOArquivoReaparece(ServicoDoVault servico)
    {
        Vault.Ligar();
        await _cenario.OperarAsync(servico);
        Vault.VencerTokensEmitidos();
        _cenario.ApagarJwt();
        await FalhaDaCifraAsync(servico);
        _cenario.DevolverJwt();

        await _cenario.OperarAsync(servico);

        Vault.Logins.Should().Be(2);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task OperacaoEmCurso_NaoEInterrompidaQuandoOutraRenovaOLogin(ServicoDoVault servico)
    {
        Vault.Ligar();
        await _cenario.OperarAsync(servico);
        Vault.ReterProximaOperacao();
        Task<byte[]> emCurso = _cenario.OperarAsync(servico);
        await Vault.OperacaoRetida;
        Vault.VencerToken();
        await _cenario.OperarAsync(servico);

        Vault.Liberar();

        (await emCurso).Should().NotBeEmpty();
        Vault.Logins.Should().Be(2);
    }

    [Fact]
    public async Task FalhaNoLoginDeUmServico_NaoExigeReinicioDoOutro()
    {
        Vault.Ligar();
        Vault.StatusDoLogin = 503;
        await FalhaDaCifraAsync(ServicoDoVault.Indice);
        Vault.StatusDoLogin = 200;

        await _cenario.OperarAsync(ServicoDoVault.Cifra);
        await _cenario.OperarAsync(ServicoDoVault.Indice);

        Vault.Logins.Should().Be(3);
    }

    [Fact]
    public async Task RegistroDaAplicacao_NaoTrazOTokenNemOJwt()
    {
        Vault.Ligar();
        Vault.StatusDoLogin = 503;
        await FalhaDaCifraAsync(ServicoDoVault.Cifra);
        Vault.StatusDoLogin = 200;
        await _cenario.OperarAsync(ServicoDoVault.Cifra);
        Vault.VencerToken();

        await _cenario.OperarAsync(ServicoDoVault.Cifra);

        string registro = string.Join('\n', _cenario.Registro.Linhas);
        registro.Should().NotBeEmpty();
        NaoTrazSegredo(registro);
    }

    [Theory]
    [InlineData(ServicoDoVault.Cifra)]
    [InlineData(ServicoDoVault.Indice)]
    public async Task TokenFixoRecusado_RepeteAOperacaoUmaVezSemPedirLogin(ServicoDoVault servico)
    {
        await using CifraLigadaAoVaultSimulado cenario = new(VaultSimulado.TokenFixo);
        cenario.Vault.Ligar();
        cenario.Vault.VencerToken();

        await cenario.OperarAsync(servico);

        cenario.Vault.Logins.Should().Be(0);
        cenario.Vault.Operacoes.Should().Be(2);
    }

    [Theory]
    [InlineData(503, 200)]
    [InlineData(403, 200)]
    [InlineData(200, 403)]
    [InlineData(200, 500)]
    public async Task ExcecaoDaCifra_NaoTrazOTokenNemOJwt(int statusDoLogin, int statusDaOperacao)
    {
        Vault.Ligar();
        Vault.StatusDoLogin = statusDoLogin;
        Vault.StatusDaOperacao = statusDaOperacao;

        EncryptionFailureException excecao = await FalhaDaCifraAsync(ServicoDoVault.Cifra);

        NaoTrazSegredo(excecao.ToString());
    }

    private static void NaoTrazSegredo(string texto) =>
        texto.Should().NotContain(VaultSimulado.PrefixoDoToken).And.NotContain(CifraLigadaAoVaultSimulado.Jwt);

    private Task<byte[]>[] IniciarSimultaneas(ServicoDoVault servico)
    {
        TaskCompletionSource largada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<byte[]>[] operacoes = [.. Enumerable.Range(0, Simultaneas).Select(_ => Task.Run(async () =>
        {
            await largada.Task;
            return await _cenario.OperarAsync(servico);
        }))];
        largada.SetResult();
        return operacoes;
    }

    private async Task<EncryptionFailureException> FalhaDaCifraAsync(ServicoDoVault servico)
    {
        Func<Task> operacao = () => _cenario.OperarAsync(servico);

        return (await operacao.Should().ThrowAsync<EncryptionFailureException>()).Which;
    }
}
