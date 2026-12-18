namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Kernel.Results;

using Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Regras.Services;

/// <summary>Reconfere as condições das identidades das bancas contra o catálogo vigente.</summary>
internal static class ReconferenciaDasCondicoesDosItensDasBancas
{
    internal static ContextoDoCatalogo Catalogo(ProcessoSeletivo processo, CatalogoVivo catalogo, ListasVaziasJaGravadas listas) => ContextoDoCatalogo.De(
        processo, [.. catalogo.Dados.Where(static dado => dado.Ativo).Select(static dado => dado.ValoresDominioDeclarados is null ? dado :
            dado with { ValoresDominio = [.. dado.ValoresDominioDeclarados.Where(static valor => valor.Ativo).Select(static valor => valor.Codigo)] })],
        catalogo.DescricoesDasModalidades).ComListasJaGravadas(listas);

    internal static FieldError[] Conferir(ProcessoSeletivo processo, ContextoDoCatalogo catalogo)
    {
        IdentidadesDasBancasDoProcesso identidades = new(processo.IdentidadesDasBancas);
        return [.. processo.CronogramaFases.SelectMany((fase, indiceDaFase) => fase.BancasRequeridas.SelectMany((banca, indiceDaBanca) =>
            DaBanca(identidades.Obter(banca.Id), $"fases[{indiceDaFase}].bancasRequeridas[{indiceDaBanca}]", catalogo))),
            .. processo.Etapas.SelectMany((etapa, indiceDaEtapa) => etapa.Bancas.SelectMany((banca, indiceDaBanca) =>
                DaBanca(identidades.Obter(banca.Id), $"etapas[{indiceDaEtapa}].bancas[{indiceDaBanca}]", catalogo)))];
    }

    private static IEnumerable<FieldError> DaBanca(IdentidadeDaBanca identidade, string campo, ContextoDoCatalogo catalogo) =>
        identidade.ItensDeConferencia.OrderBy(static item => item.Posicao).SelectMany((item, indice) =>
            item.Predicado is not { } predicado ? [] : PredicadoDnfValidador.ConferirCondicoes(predicado, catalogo.Vocabulario, null, catalogo.DominiosDinamicos, catalogo.ListasVaziasJaGravadas)
                .Select(recusa => recusa.NoPredicado.NoCaminhoDoItem($"{campo}.itensDeConferencia[{indice}].condicoes")));
}
