namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed record ModeloDaExigencia(Guid ModeloId, string Nome, IReadOnlyList<ArquivoDoModeloDaExigencia> Arquivos);

public sealed record ArquivoDoModeloDaExigencia(FormatoDoArquivoDoModelo Formato, long TamanhoBytes, string HashSha256, string ChaveNoAcervo);
