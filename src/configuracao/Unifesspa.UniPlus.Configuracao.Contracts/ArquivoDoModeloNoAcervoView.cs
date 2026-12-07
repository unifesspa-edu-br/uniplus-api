namespace Unifesspa.UniPlus.Configuracao.Contracts;

using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed record ArquivoDoModeloNoAcervoView(FormatoDoArquivoDoModelo Formato, long TamanhoBytes, string HashSha256, string ChaveNoAcervoPublico);
