namespace Unifesspa.UniPlus.Infrastructure.Core.Errors.Regras;

using Microsoft.AspNetCore.Http;

/// <summary>Códigos das regras de derivação dos dados do candidato.</summary>
internal static class ErrosDaDerivacaoDosDados
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Mapeamentos =
    [
        new("RegraDerivacao.ContribuiObrigatorio", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.regra_derivacao.contribui_obrigatorio", "Uma regra de derivação precisa contribuir um código")),
        new("RegrasDerivacaoDado.ContribuiForaDoDominio", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.regras_derivacao_dado.contribui_fora_do_dominio", "Uma regra contribui um código fora do domínio do dado")),
        new("RegrasDerivacaoDado.DerivacaoAutorreferente", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.regras_derivacao_dado.derivacao_autorreferente", "Um dado derivado não pode depender de si mesmo")),
    ];
}
