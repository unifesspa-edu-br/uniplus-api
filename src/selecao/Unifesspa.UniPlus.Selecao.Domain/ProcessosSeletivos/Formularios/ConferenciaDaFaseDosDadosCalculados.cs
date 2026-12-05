namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDaFaseDosDadosCalculados
{
    internal static IReadOnlyList<FieldError> Conferir(ConhecimentoDosDados conhecimento, CopiaDeModeloDeFormulario copia, FormularioProcesso novo)
    {
        if (conhecimento.Cronograma.FirstOrDefault(fase => fase.Id == novo.Declarado.FaseId) is not { } fase) return [];
        PontoDeUso ponto = new(fase, novo.Declarado);
        ColetaDoFormulario coleta = ColetaDoFormulario.DaCopia(novo, copia);
        return [.. Citacoes(coleta).Where(c => conhecimento.Catalogo.DadosCalculados.Contains(c.Dado)
            && Posterior(conhecimento, ponto, c.Dado, []))
            .Select(static c => new FieldError(c.Caminho, ConferenciaDasRegrasDosFormularios.DadoPosterior(), Origem: c.Dado))];
    }

    private static bool Posterior(ConhecimentoDosDados conhecimento, PontoDeUso ponto, string dado, HashSet<string> visitados) =>
        visitados.Add(dado) && (conhecimento.NoPonto(dado, ponto) == ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior
            || (conhecimento.Catalogo.DependenciasDosDerivados.GetValueOrDefault(dado) ?? [])
                .Any(dependencia => Posterior(conhecimento, ponto, dependencia, visitados)));

    private static IEnumerable<(string Caminho, string Dado)> Citacoes(ColetaDoFormulario coleta) =>
    [
        .. coleta.Itens.SelectMany(static (item, i) => item.DadosCitados.Select(dado => ($"itens[{i}]", dado))),
        .. coleta.Grupos.SelectMany(static (grupo, i) => grupo.DadosCitados.Concat(grupo.Subitens.SelectMany(static c => c.DadosCitados))
            .Select(dado => ($"grupos[{i}]", dado))),
        .. coleta.Secoes.SelectMany(static (pagina, i) => pagina.DadosCitados.Select(dado => ($"paginas[{i}]", dado))),
        .. coleta.Termos.SelectMany(static (termo, i) => termo.DadosCitados.Select(dado => ($"termos[{i}]", dado))),
    ];
}
