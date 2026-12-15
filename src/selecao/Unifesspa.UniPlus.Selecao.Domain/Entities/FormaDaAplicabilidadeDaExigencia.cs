namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class FormaDaAplicabilidadeDaExigencia
{
    internal static List<FieldError> Validar(Aplicabilidade? aplicabilidade, int? quantidadeCondicoes)
    {
        List<FieldError> erros = [];
        if (aplicabilidade is null || !Enum.IsDefined(aplicabilidade.Value))
            erros.Add(new("aplicabilidade", new DomainError(DocumentoExigido.AplicabilidadeObrigatoria,
                "A aplicabilidade da exigência documental é obrigatória e deve ser GERAL ou CONDICIONAL.")));
        if (aplicabilidade == Aplicabilidade.Geral && quantidadeCondicoes > 0)
            erros.Add(new("condicoes", new DomainError(DocumentoExigido.GeralComCondicao,
                "A exigência é geral e não pode ter condição de aplicação ativa.")));
        if (aplicabilidade == Aplicabilidade.Condicional && quantidadeCondicoes == 0)
            erros.Add(new("condicoes", new DomainError(DocumentoExigido.CondicionalSemCondicao,
                "A exigência condicional precisa de ao menos uma condição de aplicação. Inclua a condição ou torne a exigência geral.")));
        return erros;
    }
}
