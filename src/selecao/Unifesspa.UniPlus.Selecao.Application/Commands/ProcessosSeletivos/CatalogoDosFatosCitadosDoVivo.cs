namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Fatos;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// A visão do catálogo de fatos vivo que as conferências das regras de formulário e de exigência usam, montada da mesma
/// leitura do catálogo que as demais conferências da operação: a fase em que cada fato fica conhecido, os fatos declarados, os
/// de integração e as dependências dos derivados que o catálogo registra, que são os agregados sobre grupo repetível e os
/// derivados do sistema. As regras de derivação do processo entram depois, no conhecimento dos fatos.
/// </summary>
internal static class CatalogoDosFatosCitadosDoVivo
{
    internal static CatalogoDosFatosCitados De(IEnumerable<FatoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        FatoCandidatoView[] fatos = [.. catalogo];

        return new(VocabularioDeFatos.PontoResolucaoPorFato(fatos), CodigosDeOrigem(fatos, OrigemFato.Declarado), DependenciasDosDerivados(fatos))
        {
            FatosDeIntegracao = CodigosDeOrigem(fatos, OrigemFato.Integracao),
            FatosDerivadosPorRegra = [.. fatos.Where(static fato => VinculoDeFato.Usa(fato.Binding, MecanismoDoVinculo.RegraDeDerivacao)).Select(static fato => fato.Codigo)],
        };
    }

    private static string[] CodigosDeOrigem(FatoCandidatoView[] fatos, OrigemFato origem) =>
        [.. fatos.Where(fato => fato.OrigemValor == origem).Select(static fato => fato.Codigo)];

    private static Dictionary<string, IReadOnlyCollection<string>> DependenciasDosDerivados(FatoCandidatoView[] fatos)
    {
        HashSet<string> codigos = [.. fatos.Select(static fato => fato.Codigo)];
        Dictionary<string, IReadOnlyCollection<string>> dependencias = new(StringComparer.Ordinal);

        foreach ((string agregado, string membro) in VocabularioDeFatos.MembroPorAgregado(fatos))
        {
            dependencias[agregado] = [membro];
        }

        foreach ((string derivado, IReadOnlyList<string> doSistema) in DerivadosDoSistema.Dependencias.Where(par => codigos.Contains(par.Key)))
        {
            dependencias.TryAdd(derivado, doSistema);
        }

        return dependencias;
    }
}
