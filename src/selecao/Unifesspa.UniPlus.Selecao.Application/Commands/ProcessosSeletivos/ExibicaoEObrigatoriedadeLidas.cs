namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>As partes lidas das regras e as recusas de leitura.</summary>
internal sealed record ExibicaoEObrigatoriedadeLidas(
    PredicadoDnf? Exibicao, PredicadoDnf? PredicadoDaObrigatoriedade,
    Obrigatoriedade? Obrigatoriedade, IReadOnlyList<FieldError> Erros)
{
    public ExibicaoEObrigatoriedade? Completas => Erros.Count == 0 && Obrigatoriedade is not null ? new(Exibicao, Obrigatoriedade) : null;

    public ExibicaoEObrigatoriedade ParaAConferenciaDaForma => ExibicaoEObrigatoriedade.ParaConferirAForma(Exibicao, Obrigatoriedade);

    public IEnumerable<CondicaoDnf> Condicoes =>
        (Exibicao?.Clausulas ?? []).Concat(PredicadoDaObrigatoriedade?.Clausulas ?? []).SelectMany(static clausula => clausula.Condicoes);
}
