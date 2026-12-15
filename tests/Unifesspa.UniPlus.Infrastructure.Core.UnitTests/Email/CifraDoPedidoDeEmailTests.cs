namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class CifraDoPedidoDeEmailTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cifra_FalhaComConteudoPessoal_OcultaMensagemECausa(bool gravacao)
    {
        const string detalhe = "Falha no Vault para helena@example.org";
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns<Task<byte[]>>(_ => throw new InvalidOperationException(detalhe));
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns<Task<byte[]>>(_ => throw new InvalidOperationException(detalhe));
        LoggerDeCaptura logger = new();
        Func<Task> acao = gravacao
            ? async () => await PedidoDeEmail.CriarAsync(Mensagem(), cifra, DateTimeOffset.UtcNow, logger, default)
            : async () => await new PedidoDeEmail { ConteudoCifrado = [1] }.LerConteudoAsync(cifra, logger, default);
        FalhaNaCifraDoPedidoDeEmailException falha = await Assert.ThrowsAsync<FalhaNaCifraDoPedidoDeEmailException>(acao);
        Assert.Equal("Falha ao cifrar o pedido de e-mail.", falha.Message);
        Assert.Null(falha.InnerException);
        ConferirAusenciaDoDetalhe(falha, logger, detalhe);
    }

    private static void ConferirAusenciaDoDetalhe(Exception falha, LoggerDeCaptura logger, string detalhe)
    {
        Assert.DoesNotContain(detalhe, falha.ToString(), StringComparison.Ordinal);
        Assert.Single(logger.Registros);
        Assert.Contains(nameof(InvalidOperationException), logger.Registros[0], StringComparison.Ordinal);
        Assert.DoesNotContain(detalhe, logger.Registros[0], StringComparison.Ordinal);
        Assert.Null(logger.Excecao);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cifra_Cancelamento_PreservaExcecao(bool gravacao)
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns<Task<byte[]>>(_ => throw new OperationCanceledException());
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns<Task<byte[]>>(_ => throw new OperationCanceledException());
        LoggerDeCaptura logger = new();
        Func<Task> acao = gravacao
            ? async () => await PedidoDeEmail.CriarAsync(Mensagem(), cifra, DateTimeOffset.UtcNow, logger, default)
            : async () => await new PedidoDeEmail { ConteudoCifrado = [1] }.LerConteudoAsync(cifra, logger, default);
        await Assert.ThrowsAsync<OperationCanceledException>(acao);
        Assert.Empty(logger.Registros);
    }

    private static EnviarEmail Mensagem() => new(Guid.NewGuid(), "helena@example.org", "Aviso", "Olá", "<p>Olá</p>", "perfil.perfil_suspenso");

    private sealed class LoggerDeCaptura : ILogger
    {
        public List<string> Registros { get; } = [];
        public Exception? Excecao { get; private set; }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Excecao = exception;
            Registros.Add(formatter(state, exception));
        }
    }
}
