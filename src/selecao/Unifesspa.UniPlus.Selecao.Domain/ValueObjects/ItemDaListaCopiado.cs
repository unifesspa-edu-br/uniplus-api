namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>A chave e o texto de um item, como estavam no cadastro quando a lista foi lida.</summary>
public sealed record ItemDaListaCopiado(ChaveLocal Chave, string Texto);
