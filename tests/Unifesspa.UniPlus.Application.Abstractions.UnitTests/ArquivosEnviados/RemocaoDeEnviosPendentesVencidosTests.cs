namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.ArquivosEnviados;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;

public sealed class RemocaoDeEnviosPendentesVencidosTests
{
    private static readonly DateTimeOffset Agora = new(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Corte = new(2026, 10, 4, 11, 0, 0, TimeSpan.Zero);
    private readonly IArquivoEnviadoRepository _documentos = Substitute.For<IArquivoEnviadoRepository>();
    private readonly IArmazenamentoDosArquivosVerificados _storage = Substitute.For<IArmazenamentoDosArquivosVerificados>();

    public RemocaoDeEnviosPendentesVencidosTests()
    {
        _documentos.ListarPendentesVencidosAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _documentos.RemoverSePendenteVencidoAsync(
            Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(ExecutaAsRemocoesDosObjetos);
    }

    [Fact(DisplayName = "Só conta como vencido o pendente que passou do prazo há mais que a tolerância")]
    public async Task Vencido_ContaATolerancia()
    {
        RemocaoDeEnviosPendentesVencidos.Tolerancia.Should().Be(TimeSpan.FromHours(1));

        await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos, _storage.RemoverAsync)], CancellationToken.None);

        await _documentos.Received(1).ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Falha ao remover a cópia gravada não conta o registro como removido")]
    public async Task FalhaAoRemoverObjeto_NaoContaORegistro()
    {
        ArquivoPendenteVencido documento = Pendente("documentos-a-publicar", 2);
        _documentos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([documento]);
        _storage.RemoverAsync(documento.ChavesDeObjeto[1], Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("armazenamento indisponível"));

        int removidos = await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos, _storage.RemoverAsync)], CancellationToken.None);

        removidos.Should().Be(0);
    }

    [Fact(DisplayName = "Lote cheio sem falha leva à consulta do lote seguinte")]
    public async Task LoteCheio_ConsultaOLoteSeguinte()
    {
        ArquivoPendenteVencido[] primeiro = [.. Enumerable.Range(0, RemocaoDeEnviosPendentesVencidos.TamanhoDoLote)
            .Select(_ => Pendente("documentos-a-publicar", 1))];
        ArquivoPendenteVencido ultimo = Pendente("documentos-a-publicar", 1);
        _documentos.ListarPendentesVencidosAsync(Corte, RemocaoDeEnviosPendentesVencidos.TamanhoDoLote, Arg.Any<CancellationToken>())
            .Returns(primeiro, [ultimo]);

        int removidos = await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos, _storage.RemoverAsync)], CancellationToken.None);

        removidos.Should().Be(RemocaoDeEnviosPendentesVencidos.TamanhoDoLote + 1);
        await _documentos.Received(1).RemoverSePendenteVencidoAsync(
            ultimo.Id, Corte, Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Lote com falha encerra a execução em vez de insistir contra o armazenamento")]
    public async Task LoteComFalha_EncerraAExecucao()
    {
        ArquivoPendenteVencido[] lote = [.. Enumerable.Range(0, RemocaoDeEnviosPendentesVencidos.TamanhoDoLote)
            .Select(_ => Pendente("documentos-a-publicar", 1))];
        // A segunda consulta devolveria o mesmo lote — o que falhou continua vencido.
        _documentos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(lote, lote, []);
        _storage.RemoverAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("armazenamento indisponível"));

        await Remocao().RemoverAsync([new FonteDeEnviosPendentes(_documentos, _storage.RemoverAsync)], CancellationToken.None);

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

        await remocao.RemoverAsync([new(_documentos, _storage.RemoverAsync), new(outraFonte, _storage.RemoverAsync)], CancellationToken.None);

        relogio.Received(1).GetUtcNow();
        await outraFonte.Received(1).ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    private static RemocaoDeEnviosPendentesVencidos Remocao() =>
        new(new RelogioFixo(Agora), NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance);

    private static async Task<bool> ExecutaAsRemocoesDosObjetos(NSubstitute.Core.CallInfo chamada)
    {
        await chamada.Arg<Func<CancellationToken, Task>>()(chamada.Arg<CancellationToken>()).ConfigureAwait(false);
        return true;
    }

    private static ArquivoPendenteVencido Pendente(string prefixo, int quantidadeDeChaves)
    {
        Guid id = Guid.CreateVersion7();
        return new ArquivoPendenteVencido(
            id, [.. Enumerable.Range(0, quantidadeDeChaves).Select(n => $"selecao/{prefixo}/{id:D}/{n}.bin")]);
    }

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
