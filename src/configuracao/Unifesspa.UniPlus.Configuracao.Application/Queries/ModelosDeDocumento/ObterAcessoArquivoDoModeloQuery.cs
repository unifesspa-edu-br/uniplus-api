namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ObterAcessoArquivoDoModeloQuery(Guid ModeloId, Guid ArquivoId) : IQuery<Result<AcessoArquivoDoModeloDto>>;
public sealed record AcessoArquivoDoModeloDto(Uri Url, DateTimeOffset ExpiraEm);
