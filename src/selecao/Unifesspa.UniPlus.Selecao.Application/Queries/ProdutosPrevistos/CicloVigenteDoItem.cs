namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O ciclo em que o item está hoje.</summary>
/// <param name="Numero">O número do ciclo, a partir de 1.</param>
/// <param name="Publicacao">A publicação original do ciclo; nula enquanto o ciclo está aberto.</param>
/// <param name="PublicacaoSubstituida">A publicação original do ciclo anterior que este ciclo substitui; nula no ciclo 1.</param>
internal sealed record CicloVigenteDoItem(int Numero, AtoDoProcesso? Publicacao, AtoDoProcesso? PublicacaoSubstituida)
{
    public bool EstaPublicado => Publicacao is not null;
}
