namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O quadro de pesos por área do ENEM que a classificação congela, tirado da resolução que o cadastro tem agora: as linhas viram os
/// grupos congelados e os grupos sem linha ficam pelo rótulo. O domínio confere cada linha, então as recusas dele voltam como resultado, no campo da resolução, como no pedido de definição da classificação.
/// </summary>
internal static class CopiaDoQuadroDePesos
{
    internal static Result<QuadroDePesosCitado> De(ResolucaoPesoAreaEnemView resolucao)
    {
        ArgumentNullException.ThrowIfNull(resolucao);

        Result<GrupoPesoAreaEnemCongelado>[] grupos = [.. resolucao.Linhas.Select(QuadroDePesosResolvido.CopiarLinha)];
        FieldError[] recusas = [.. grupos.SelectMany(static grupo => grupo.Errors).Select(static erro => new FieldError(ConfiguracaoClassificacao.CampoResolucaoPesoAreaEnem, erro.Error))];

        return recusas.Length > 0
            ? Result<QuadroDePesosCitado>.ValidationFailure(recusas)
            : Result<QuadroDePesosCitado>.Success(new(
                [.. grupos.Select(static grupo => grupo.Value!)],
                [.. resolucao.GruposAusentes.Select(static grupo => grupo.Rotulo)]));
    }
}
