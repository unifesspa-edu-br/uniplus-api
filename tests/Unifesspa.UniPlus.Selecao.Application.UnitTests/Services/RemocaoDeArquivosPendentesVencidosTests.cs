namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class RemocaoDeArquivosPendentesVencidosTests
{
    private static readonly DateTimeOffset Agora = new(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);

    /// <summary>O instante até o qual o pendente conta como vencido: a tolerância antes de agora.</summary>
    private static readonly DateTimeOffset Corte = Agora - RemocaoDeEnviosPendentesVencidos.Tolerancia;

    private readonly IDocumentoAPublicarRepository _documentos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly IDocumentoDaInscricaoRepository _inscricoes = Substitute.For<IDocumentoDaInscricaoRepository>();
    private readonly IArquivosAApagarRepository _arquivosAApagar = Substitute.For<IArquivosAApagarRepository>();
    private readonly ITermoAssinadoDaBancaRepository _termos = Substitute.For<ITermoAssinadoDaBancaRepository>();
    private readonly IArquivoDoCandidatoStorage _storage = Substitute.For<IArquivoDoCandidatoStorage>();

    public RemocaoDeArquivosPendentesVencidosTests()
    {
        foreach (IArquivoEnviadoRepository repositorio in new IArquivoEnviadoRepository[] { _documentos, _inscricoes, _termos })
        {
            repositorio.ListarPendentesVencidosAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns([]);
            repositorio.RemoverSePendenteVencidoAsync(
                    Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
                .Returns(true);
        }
    }

    [Fact(DisplayName = "O pendente do documento sai sem tocar o armazenamento")]
    public async Task PendenteVencido_NaoTocaOArmazenamento()
    {
        ArquivoPendenteVencido documento = Pendente();
        _documentos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([documento]);

        int removidos = await Remocao().ExecutarAsync(CancellationToken.None);

        removidos.Should().Be(1);
        await _storage.DidNotReceive().RemoverDefinitivoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O pendente do candidato sai sem tocar o armazenamento")]
    public async Task PendenteDoCandidato_NaoTocaOArmazenamento()
    {
        ArquivoPendenteVencido candidato = Pendente();
        _inscricoes.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([candidato]);

        int removidos = await Remocao().ExecutarAsync(CancellationToken.None);

        removidos.Should().Be(1);
        await _storage.DidNotReceive().RemoverDefinitivoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O envio do termo nunca concluído sai")]
    public async Task PendenteDoTermo_Sai()
    {
        ArquivoPendenteVencido termo = Pendente();
        _termos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([termo]);

        int removidos = await Remocao().ExecutarAsync(CancellationToken.None);

        removidos.Should().Be(1);
        await _termos.Received(1).RemoverSePendenteVencidoAsync(termo.Id, Corte, Arg.Any<CancellationToken>());
    }

    private RemocaoDeArquivosPendentesVencidos Remocao() => new(
        _documentos, _inscricoes, _termos,
        new RemocaoDeEnviosPendentesVencidos(new RelogioFixo(Agora), NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance),
        new RemocaoDosArquivosAApagar(_arquivosAApagar, _storage, new RelogioFixo(Agora), NullLogger<RemocaoDosArquivosAApagar>.Instance));

    private static ArquivoPendenteVencido Pendente() => new(Guid.CreateVersion7());

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
