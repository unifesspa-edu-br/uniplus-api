namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>Um formato do cadastro, com o código e o nome apresentados ao autor.</summary>
public sealed record FormatoDoTipoView(string Codigo, string Nome);

/// <summary>Os formatos e o tamanho máximo declarados no cadastro do tipo.</summary>
public sealed record PadraoDeArquivoDoTipoView(IReadOnlyList<FormatoDoTipoView> Formatos, long TamanhoMaximoBytes);
