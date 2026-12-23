namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Assinantes;

using Kernel.Results;

using Services;

/// <summary>
/// Confere os assinantes que a gravação do cronograma declara em cada fase: só a pessoa que o cadastro de assinantes não reconhece, por não ter
/// confirmado o aceite ou por não estar nele, recusa a gravação, no campo <c>fases[n].assinantes[m]</c>. As demais causas (repetida, inativa, sem aceite vigente
/// e sem autoridade pela unidade da fase) aparecem no diagnóstico do rascunho e impedem o congelamento, como no documento da
/// configuração. A conferência depende só do corpo e do cadastro, e por isso roda mesmo quando a montagem das fases recusa.
/// </summary>
public sealed class ConferenciaDosAssinantesDoCronograma(LeituraDosAssinantesDaConfiguracao leitura)
{
    internal async Task<IReadOnlyList<FieldError>> ConferirAsync(IReadOnlyList<FaseCronogramaInput> fases, CancellationToken cancellationToken)
    {
        string[] codigos = [.. fases.SelectMany(static fase => fase.Assinantes ?? [])];
        if (codigos.Length == 0)
        {
            return [];
        }

        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas = await leitura.LerPessoasAsync(codigos, cancellationToken).ConfigureAwait(false);
        return [.. fases.Select(static (fase, indice) => (fase, indice))
            .SelectMany(item => ConferenciaDosAssinantesDasFases.Desconhecidos(item.fase.Assinantes ?? [], pessoas, $"fases[{item.indice}].assinantes"))];
    }
}
