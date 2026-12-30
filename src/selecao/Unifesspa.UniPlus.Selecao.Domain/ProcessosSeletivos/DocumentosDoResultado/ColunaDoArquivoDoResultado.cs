namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>O cabeçalho de uma coluna do arquivo e sua indicação de identificação da pessoa.</summary>
public sealed record ColunaDoArquivoDoResultado(string Cabecalho, bool IdentificaPessoa);
