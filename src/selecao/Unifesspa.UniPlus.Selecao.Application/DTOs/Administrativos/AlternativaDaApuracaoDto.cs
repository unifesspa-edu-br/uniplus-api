namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed record AlternativaDaApuracaoDto(
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.posicao")] int Posicao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.condicoes")] IReadOnlyList<CondicaoDaApuracaoDto> Condicoes);
