namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ObterModeloDeDocumentoQuery(Guid Id) : IQuery<Result<ModeloDeDocumentoDoCadastroDto>>;
