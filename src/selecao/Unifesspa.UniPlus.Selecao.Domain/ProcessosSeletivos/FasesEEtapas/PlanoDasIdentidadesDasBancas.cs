namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

internal static class PlanoDasIdentidadesDasBancas
{
    internal static Troca<IdentidadeDaBanca> Planejar(
        IEnumerable<IdentidadeDaBanca> atuais, IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas)
    {
        IdentidadeDaBanca[] declaradas = [.. fases.SelectMany(static fase => fase.BancasRequeridas).Select(IdentidadeDaBanca.DeclaradaEm)
            .Concat(etapas.SelectMany(static etapa => etapa.Bancas).Select(IdentidadeDaBanca.DeclaradaEm))];
        IdentidadeDaBanca[] existentes = [.. atuais];
        HashSet<Guid> idsDeclarados = [.. declaradas.Select(static identidade => identidade.Id)];
        HashSet<Guid> idsAtuais = [.. existentes.Select(static identidade => identidade.Id)];

        return Troca.Substituindo(existentes.Where(identidade => !idsDeclarados.Contains(identidade.Id)),
            declaradas.Where(identidade => !idsAtuais.Contains(identidade.Id)));
    }
}
