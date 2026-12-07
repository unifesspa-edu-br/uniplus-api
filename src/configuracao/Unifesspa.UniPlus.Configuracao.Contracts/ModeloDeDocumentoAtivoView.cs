namespace Unifesspa.UniPlus.Configuracao.Contracts;

public sealed record ModeloDeDocumentoAtivoView(Guid Id, Guid TipoDocumentoId, string Nome, IReadOnlyList<ArquivoDoModeloNoAcervoView> Arquivos);
