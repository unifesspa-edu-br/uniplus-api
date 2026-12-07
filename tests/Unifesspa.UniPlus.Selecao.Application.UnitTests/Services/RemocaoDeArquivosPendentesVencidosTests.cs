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
    private readonly IModeloDeDocumentoRepository _modelos = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IDocumentoDaInscricaoRepository _inscricoes = Substitute.For<IDocumentoDaInscricaoRepository>();
    private readonly IArquivoArmazenadoStorage _storage = Substitute.For<IArquivoArmazenadoStorage>();

    public RemocaoDeArquivosPendentesVencidosTests()
    {
        foreach (IArquivoEnviadoRepository repositorio in new IArquivoEnviadoRepository[] { _documentos, _modelos, _inscricoes })
        {
            repositorio.ListarPendentesVencidosAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns([]);
            repositorio.RemoverSePendenteVencidoAsync(
                    Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
                .Returns(ExecutaAsRemocoesDosObjetos);
        }
    }

    [Fact(DisplayName = "O pendente do documento sai sem armazenamento e o modelo remove suas chaves")]
    public async Task PendenteVencido_RemoveTodasAsChavesDeObjeto()
    {
        ArquivoPendenteVencido documento = Pendente("documentos-a-publicar", 2);
        ArquivoPendenteVencido modelo = Pendente("modelos-de-documento", 2);
        _documentos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([documento]);
        _modelos.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([modelo]);

        int removidos = await Remocao().ExecutarAsync(CancellationToken.None);

        removidos.Should().Be(2);
        string[] chaves = [.. modelo.ChavesDeObjeto];
        await Task.WhenAll(documento.ChavesDeObjeto.Select(chave => _storage.DidNotReceive().RemoverAsync(chave, Arg.Any<CancellationToken>())));
        await Task.WhenAll(chaves.Select(chave => _storage.Received(1).RemoverAsync(chave, Arg.Any<CancellationToken>())));
    }

    [Fact(DisplayName = "O pendente do candidato sai sem tocar o armazenamento")]
    public async Task PendenteDoCandidato_NaoTocaOArmazenamento()
    {
        ArquivoPendenteVencido candidato = Pendente("candidato", 0);
        _inscricoes.ListarPendentesVencidosAsync(Corte, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([candidato]);

        int removidos = await Remocao().ExecutarAsync(CancellationToken.None);

        removidos.Should().Be(1);
        await _storage.DidNotReceive().RemoverAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private RemocaoDeArquivosPendentesVencidos Remocao() => new(
        _documentos, _modelos, _inscricoes, _storage,
        new RemocaoDeEnviosPendentesVencidos(new RelogioFixo(Agora), NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance),
        new RemocaoDosArquivosAApagar(_inscricoes, Substitute.For<IArquivoDoCandidatoStorage>(), new RelogioFixo(Agora), NullLogger<RemocaoDosArquivosAApagar>.Instance));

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
