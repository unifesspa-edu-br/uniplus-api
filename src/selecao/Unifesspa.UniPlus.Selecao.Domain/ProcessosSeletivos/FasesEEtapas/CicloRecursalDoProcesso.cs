namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O fechamento do ciclo recursal do processo: cada fase e cada etapa que publica resultado preliminar publica, nela mesma, o definitivo do mesmo tipo de ato.</summary>
public static class CicloRecursalDoProcesso
{
    public static IReadOnlyList<FieldError> Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, NomesDosTiposDeAto nomes)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(nomes);

        return [.. cronograma.ConferirFechamentoDoCiclo(nomes), .. etapas.ConferirFechamentoDoCiclo(nomes)];
    }

    public static ItemConformidade Item(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, NomesDosTiposDeAto nomes)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(nomes);

        FaseOuEtapaCitada[] partes = [.. cronograma.Fases.Where(static fase => fase.ParteRecusadaEm(FaseDeclarada.ListaDosProdutos)).Select(static fase => fase.Citada),
            .. etapas.Etapas.Where(static etapa => etapa.ParteRecusadaEm(EtapaDeclarada.ListaDosProdutos)).Select(static etapa => etapa.Citada)];
        return new ItemConformidade(
            "cronograma_conclusao_do_ciclo_recursal",
            DimensaoConformidade.Cronograma,
            FaseOuEtapaCitada.ComParteRecusada("Cronograma: a fase ou a etapa que publica resultado preliminar publica, nela mesma, o definitivo do mesmo tipo de ato", partes),
            partes.Length == 0 && Conferir(cronograma, etapas, nomes).Count == 0);
    }

}
