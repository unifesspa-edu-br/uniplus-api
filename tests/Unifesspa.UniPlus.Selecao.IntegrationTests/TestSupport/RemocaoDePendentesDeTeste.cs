namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

internal static class RemocaoDePendentesDeTeste
{
    public static async Task ExecutarAsync(ProcessoSeletivoDbFixture banco, ArquivoArmazenadoStorageService armazenamento, TimeProvider relogio)
    {
        await using UniPlusDbContext contexto = banco.CreateDbContext();
        DocumentoDaInscricaoRepository inscricoes = new(contexto);
        RemocaoDeArquivosPendentesVencidos remocao = new(
            new DocumentoAPublicarRepository(contexto),
            new ModeloDeDocumentoRepository(contexto),
            inscricoes,
            armazenamento,
            new RemocaoDeEnviosPendentesVencidos(relogio, NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance),
            new RemocaoDosArquivosAApagar(inscricoes, Substitute.For<IArquivoDoCandidatoStorage>(), relogio,
                NullLogger<RemocaoDosArquivosAApagar>.Instance));
        await remocao.ExecutarAsync(CancellationToken.None);
    }
}
