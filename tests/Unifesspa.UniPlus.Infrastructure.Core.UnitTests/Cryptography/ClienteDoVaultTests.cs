namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using VaultSharp;
using VaultSharp.V1.AuthMethods.Token;

/// <summary>Quando o login de um cliente do Vault conta como falho e o que isso impede.</summary>
public sealed class ClienteDoVaultTests
{
    [Fact]
    public async Task LoginCancelado_ContaComoFalhaENaoExecutaAOperacao()
    {
        ClienteDoVault cliente = Criar(() => Task.FromCanceled(new CancellationToken(canceled: true)));

        await FalhaSemExecutarAsync<OperationCanceledException>(cliente);

        cliente.LoginFalhou.Should().BeTrue();
    }

    [Fact]
    public async Task LoginComErro_ContaComoFalhaENaoExecutaAOperacao()
    {
        ClienteDoVault cliente = Criar(() => Task.FromException(new HttpRequestException("erro de teste")));

        await FalhaSemExecutarAsync<HttpRequestException>(cliente);

        cliente.LoginFalhou.Should().BeTrue();
    }

    [Fact]
    public async Task ErroLancadoAntesDeOLoginComecar_ContaComoFalhaENaoExecutaAOperacao()
    {
        ClienteDoVault cliente = Criar(() => throw new HttpRequestException("erro de teste"));

        await FalhaSemExecutarAsync<HttpRequestException>(cliente);

        cliente.LoginFalhou.Should().BeTrue();
    }

    [Fact]
    public async Task LoginEmAndamento_NaoContaComoFalha()
    {
        TaskCompletionSource login = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ClienteDoVault cliente = Criar(() => login.Task);
        cliente.LoginFalhou.Should().BeFalse("o login ainda não começou");

        Task<int> operacao = cliente.ExecutarAsync(_ => Task.FromResult(1));

        operacao.IsCompleted.Should().BeFalse();
        cliente.LoginFalhou.Should().BeFalse();
        login.SetResult();
        (await operacao).Should().Be(1);
        cliente.LoginFalhou.Should().BeFalse();
    }

    [Fact]
    public async Task FalhaDaOperacao_NaoContaComoFalhaDoLogin()
    {
        ClienteDoVault cliente = Criar(() => Task.CompletedTask);

        Func<Task> operacao = () => cliente.ExecutarAsync<int>(_ => throw new HttpRequestException("erro de teste"));

        await operacao.Should().ThrowAsync<HttpRequestException>();
        cliente.LoginFalhou.Should().BeFalse();
    }

    private static ClienteDoVault Criar(Func<Task> entrar) => new(
        new VaultClient(new VaultClientSettings("http://127.0.0.1:1", new TokenAuthMethodInfo("sem-valor"))),
        entrar);

    private static async Task FalhaSemExecutarAsync<TExcecao>(ClienteDoVault cliente)
        where TExcecao : Exception
    {
        bool executou = false;
        Func<Task> operacao = () => cliente.ExecutarAsync(_ => Task.FromResult(executou = true));

        await operacao.Should().ThrowAsync<TExcecao>();
        executou.Should().BeFalse();
    }
}
