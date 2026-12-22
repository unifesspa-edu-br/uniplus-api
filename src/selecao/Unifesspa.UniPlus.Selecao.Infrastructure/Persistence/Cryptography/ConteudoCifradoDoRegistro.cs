namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>O conteúdo cifrado de um registro e o HMAC que o prende a ele, gravados sempre juntos.</summary>
internal sealed record ConteudoCifradoDoRegistro(byte[] Cifrado, byte[] Hmac);
