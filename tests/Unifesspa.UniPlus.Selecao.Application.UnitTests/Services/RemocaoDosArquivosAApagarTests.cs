namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class RemocaoDosArquivosAApagarTests
{
    private static readonly DateTimeOffset Agora = new(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
    private readonly IDocumentoDaInscricaoRepository _repositorio = Substitute.For<IDocumentoDaInscricaoRepository>();
    private readonly IArquivoDoCandidatoStorage _armazenamento = Substitute.For<IArquivoDoCandidatoStorage>();

    [Fact]
    public async Task RemoverAsync_ObjetoRemovido_RemoveChaveAgendada()
    {
        ArquivoAApagar arquivo = ArquivoAApagar.Agendar("arquivo/definitivo", Agora);
        _repositorio.ListarChavesVencidasAsync(Agora, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([arquivo]);

        await Remocao().RemoverAsync(CancellationToken.None);

        await _armazenamento.Received(1).RemoverDefinitivoAsync(arquivo.ObjectKey, Arg.Any<CancellationToken>());
        await _repositorio.Received(1).RemoverChaveAgendadaAsync(arquivo.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoverAsync_FalhaAoRemoverObjeto_PreservaChaveAgendada()
    {
        ArquivoAApagar arquivo = ArquivoAApagar.Agendar("arquivo/definitivo", Agora);
        _repositorio.ListarChavesVencidasAsync(Agora, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([arquivo]);
        _armazenamento.RemoverDefinitivoAsync(arquivo.ObjectKey, Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException());

        await Remocao().RemoverAsync(CancellationToken.None);

        await _repositorio.DidNotReceive().RemoverChaveAgendadaAsync(arquivo.Id, Arg.Any<CancellationToken>());
    }

    private RemocaoDosArquivosAApagar Remocao() =>
        new(_repositorio, _armazenamento, new RelogioFixo(), NullLogger<RemocaoDosArquivosAApagar>.Instance);

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
