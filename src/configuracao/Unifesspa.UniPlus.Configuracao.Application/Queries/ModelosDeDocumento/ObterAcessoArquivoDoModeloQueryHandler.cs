namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterAcessoArquivoDoModeloQueryHandler
{
    public static async Task<Result<AcessoArquivoDoModeloDto>> Handle(ObterAcessoArquivoDoModeloQuery query,
        IModeloDeDocumentoRepository repository, IArmazenamentoDosArquivosVerificados storage, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(clock);
        ModeloDeDocumento? modelo = await repository.ObterPorIdParaLeituraAsync(query.ModeloId, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return Result<AcessoArquivoDoModeloDto>.Failure(RecusasDoModeloDeDocumento.NaoEncontrado);
        ArquivoDoModeloDeDocumento? arquivo = modelo.Arquivos.FirstOrDefault(a => a.Id == query.ArquivoId && a.Situacao == SituacaoDoArquivoDoModelo.Confirmado);
        if (arquivo?.ObjectKeyConfirmado is null) return Result<AcessoArquivoDoModeloDto>.Failure(RecusasDoModeloDeDocumento.ArquivoNaoEncontrado);
        DateTimeOffset expiraEm = clock.GetUtcNow().Add(PrazosDoArquivoEnviado.Leitura);
        string url = await storage.GerarUrlDeLeituraAsync(arquivo.ObjectKeyConfirmado, arquivo.NomeArquivo, PrazosDoArquivoEnviado.Leitura, cancellationToken).ConfigureAwait(false);
        return Result<AcessoArquivoDoModeloDto>.Success(new(new Uri(url, UriKind.Absolute), expiraEm));
    }
}
