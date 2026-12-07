namespace Unifesspa.UniPlus.Selecao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class CorrecaoESubstituicaoDaPublicacaoMapping
{
    internal static CorrecaoDaPublicacaoDto? Correcao(CorrecaoDoAto? correcao) => correcao is null ? null :
        new(correcao.AtoId, correcao.TipoNome, correcao.Numero, CodigoComRotulo<NaturezaDaCorrecao>.De(correcao.Natureza));

    internal static SubstituicaoDaPublicacaoDto? Substituicao(SubstituicaoDoAto? substituicao) => substituicao is null ? null :
        new(substituicao.AtoId, substituicao.TipoNome, substituicao.Numero, substituicao.DataDoAto);
}
