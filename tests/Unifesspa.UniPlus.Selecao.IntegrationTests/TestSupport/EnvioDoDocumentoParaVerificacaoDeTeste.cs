namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class EnvioDoDocumentoParaVerificacaoDeTeste(UniPlusDbContext context)
{
    public async Task<bool> EnviarAsync(Guid id, CancellationToken cancellationToken = default)
    {
        DocumentoAPublicar? documento = await new DocumentoAPublicarRepository(context)
            .ObterParaMutacaoAsync(id, cancellationToken);
        if (documento is null || documento.EnviarParaVerificacao("etag-de-teste").IsFailure) return false;
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }
    public async Task RegistrarVerificadoAsync(DocumentoAPublicar documento, long tamanho, string hash)
    {
        ArgumentNullException.ThrowIfNull(documento);
        IArquivoEnviado arquivo = documento;
        ResultadoDaVerificacaoDeArquivo resultado = new(documento.Id, VeredictoDaVerificacao.Verificado,
            MotivoDaRecusa.NaoSeAplica, hash, tamanho,
            Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados.FormatosDoContratoDoVerificador.ParaContrato(arquivo.FormatoDoConteudo));
        await RegistrarResultadoAsync(resultado);
    }
    public Task<IEnumerable<object>> RegistrarResultadoAsync(ResultadoDaVerificacaoDeArquivo resultado) =>
        RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler.Handle(
            resultado, new DocumentoAPublicarRepository(context),
            new ProcessoSeletivoRepository(context, TimeProvider.System, Options.Create(new TravaDoProcessoOptions())), context, new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), NullLogger.Instance, default);
}
