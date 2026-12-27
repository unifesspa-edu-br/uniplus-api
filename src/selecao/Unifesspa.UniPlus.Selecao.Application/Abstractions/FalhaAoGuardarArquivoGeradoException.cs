namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>O armazenamento não aceitou o arquivo que o sistema gerou. A mensagem é fixa; o que o armazenamento respondeu fica na causa.</summary>
public sealed class FalhaAoGuardarArquivoGeradoException(Exception causa)
    : Exception("O armazenamento não aceitou o arquivo gerado.", causa);
