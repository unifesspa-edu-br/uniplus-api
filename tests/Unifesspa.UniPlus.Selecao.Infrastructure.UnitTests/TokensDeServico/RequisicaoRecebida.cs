namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

/// <summary>O que chegou à rede simulada, copiado na hora do envio.</summary>
internal sealed record RequisicaoRecebida(Uri Endereco, string? Token, string Corpo);
