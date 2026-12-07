namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.ArquivosEnviados;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.ArquivosEnviados;

public sealed class RemocaoDeEnviosPendentesVencidosTests
{
    private static readonly DateTimeOffset Agora = new(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Corte = new(2026, 10, 4, 11, 0, 0, TimeSpan.Zero);
    private readonly IArquivoEnviadoRepository _documentos = Substitute.For<IArquivoEnviadoRepository>();

    public RemocaoDeEnviosPendentesVencidosTests()
    {
        _documentos.ListarPendentesVencidosAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _documentos.RemoverSePendenteVencidoAsync(
            Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(true);
    }

    [Fact(DisplayName = "Só conta como vencido o pendente que passou do prazo há mais que a tolerância")]
    public async Task Vencido_ContaATolerancia()
    {
        RemocaoDeEnviosPendentesVencidos.Tolerancia.Should().Be(TimeSpan.FromHours(1));

        await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos)], CancellationToken.None);

        await _documentos.Received(1).ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Falha ao remover o registro não o conta como removido")]
    public async Task FalhaAoRemoverRegistro_NaoContaORegistro()
    {
        ArquivoPendenteVencido documento = Pendente();
        _documentos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([documento]);
        _documentos.RemoverSePendenteVencidoAsync(documento.Id, Corte, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("falha no repositório"));

        int removidos = await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos)], CancellationToken.None);

        removidos.Should().Be(0);
    }

    [Fact(DisplayName = "Lote cheio sem falha leva à consulta do lote seguinte")]
    public async Task LoteCheio_ConsultaOLoteSeguinte()
    {
        ArquivoPendenteVencido[] primeiro = [.. Enumerable.Range(0, RemocaoDeEnviosPendentesVencidos.TamanhoDoLote)
            .Select(_ => Pendente())];
        ArquivoPendenteVencido ultimo = Pendente();
        _documentos.ListarPendentesVencidosAsync(Corte, RemocaoDeEnviosPendentesVencidos.TamanhoDoLote, Arg.Any<CancellationToken>())
            .Returns(primeiro, [ultimo]);

        int removidos = await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos)], CancellationToken.None);

        removidos.Should().Be(RemocaoDeEnviosPendentesVencidos.TamanhoDoLote + 1);
        await _documentos.Received(1).RemoverSePendenteVencidoAsync(
            ultimo.Id, Corte, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Lote com falha encerra a execução em vez de repetir a consulta")]
    public async Task LoteComFalha_EncerraAExecucao()
    {
        ArquivoPendenteVencido[] lote = [.. Enumerable.Range(0, RemocaoDeEnviosPendentesVencidos.TamanhoDoLote)
            .Select(_ => Pendente())];
        // A segunda consulta devolveria o mesmo lote — o que falhou continua vencido.
        _documentos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(lote, lote, []);
        _documentos.RemoverSePendenteVencidoAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("falha no repositório"));

        await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos)], CancellationToken.None);

        await _documentos.Received(1)
            .ListarPendentesVencidosAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoverAsync_ComMaisDeUmaFonte_CalculaOCorteUmaVez()
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(Agora, Agora.AddMinutes(1));
        IArquivoEnviadoRepository outraFonte = Substitute.For<IArquivoEnviadoRepository>();
        outraFonte.ListarPendentesVencidosAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        RemocaoDeEnviosPendentesVencidos remocao = new(relogio, NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance);

        await remocao.RemoverAsync([new(_documentos), new(outraFonte)], CancellationToken.None);

        relogio.Received(1).GetUtcNow();
        await outraFonte.Received(1).ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    private static RemocaoDeEnviosPendentesVencidos Remocao() =>
        new(new RelogioFixo(Agora), NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance);

    private static ArquivoPendenteVencido Pendente() => new(Guid.CreateVersion7());

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
