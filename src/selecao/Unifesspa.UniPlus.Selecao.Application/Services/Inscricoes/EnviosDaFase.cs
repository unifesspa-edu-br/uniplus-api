namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.ProcessosSeletivos.Formularios;

internal static class EnviosDaFase
{
    public static HashSet<CodigoDoFormulario> Codigos(string fase, IEnumerable<CodigoDoFormulario> formularios, IReadOnlyList<EnvioDeFormulario> enviados)
    {
        HashSet<string> codigos = enviados.Where(e => e.FaseChave == fase)
            .Select(e => e.FormularioCodigo).ToHashSet(StringComparer.Ordinal);
        return formularios.Where(c => codigos.Contains(c.Valor)).ToHashSet();
    }
}
