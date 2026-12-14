namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.ProcessosSeletivos.Formularios;

internal static class EnviosDaFase
{
    public static IReadOnlyList<EnvioDeFormulario> Da(string fase, IEnumerable<EnvioDeFormulario> enviados) =>
        [.. enviados.Where(e => e.FaseChave == fase)];

    public static HashSet<CodigoDoFormulario> Codigos(IEnumerable<CodigoDoFormulario> formularios, IEnumerable<EnvioDeFormulario> enviadosDaFase)
    {
        HashSet<string> codigos = enviadosDaFase.Select(e => e.FormularioCodigo).ToHashSet(StringComparer.Ordinal);
        return formularios.Where(c => codigos.Contains(c.Valor)).ToHashSet();
    }
}
