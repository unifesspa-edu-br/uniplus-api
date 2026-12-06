namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed record ModeloDeDocumentoDoCadastroDto(Guid Id, string Nome, string? Descricao,
    TipoDoModeloDto TipoDeDocumento, CodigoComRotulo<SituacaoDoModeloDeDocumento> Situacao,
    IReadOnlyList<ArquivoDoModeloDto> Arquivos, DateTimeOffset? AtualizadoEm);

public sealed record TipoDoModeloDto(Guid Id, string Codigo, string Nome);

public sealed record ArquivoDoModeloDto(Guid Id, CodigoComRotulo<FormatoDoArquivoDoModelo> Formato,
    string NomeArquivo, long? TamanhoBytes, DateTimeOffset? ConfirmadoEm)
{
    public required CodigoComRotulo<SituacaoDoArquivoDoModelo> Situacao { get; init; }
    public string? MotivoDaRecusa { get; init; }
    public string? Mensagem { get; init; }
}
