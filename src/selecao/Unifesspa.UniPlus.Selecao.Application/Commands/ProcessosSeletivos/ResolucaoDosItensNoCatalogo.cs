namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

/// <summary>Resolve os itens e grupos contra o catálogo já lido.</summary>
internal static class ResolucaoDosItensNoCatalogo
{
    internal static ColetaResolvida Resolver(ProcessoSeletivo processo, ColetaMesclada coleta, ContextoDoCatalogo contexto)
    {
        ItensLidos itensLidos = LeituraDosItensDoFormulario.Ler(coleta.Itens, contexto);
        GruposLidos gruposLidos = LeituraDosItensDoFormulario.LerGrupos(coleta.Grupos, contexto);
        (List<DadoColetado> dados, List<FieldError> erros, List<int> indicesDosItens) = EscritaDosItens.Resolver(itensLidos, contexto, "itens", false);
        (List<GrupoColetado> grupos, List<FieldError> errosDosGrupos, List<IndicesDoGrupo> indicesDosGrupos) = EscritaDosItens.ResolverGrupos(gruposLidos, contexto);
        List<FieldError> vinculoNovo = RecusasDoVinculoNovo(processo, contexto, itensLidos, gruposLidos);
        return new ColetaResolvida(dados, grupos, [.. erros, .. errosDosGrupos, .. coleta.RecusasDaSecao, .. vinculoNovo], CatalogoDosDadosCitadosDoVivo.De(contexto.Dados.Values),
            DadosNaoJulgados(coleta, contexto, dados, grupos, erros.Concat(errosDosGrupos)),
            [.. itensLidos.Itens.Select(static item => item.Configuracao?.Impedimento)], new IndicesDasPartesAceitas(indicesDosItens, indicesDosGrupos));
    }

    private static HashSet<string> DadosNaoJulgados(ColetaMesclada coleta, ContextoDoCatalogo contexto,
        IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos, IEnumerable<FieldError> erros)
    {
        HashSet<string> recusados = new(DadosRecusados(coleta.Itens ?? [], dados, coleta.Grupos, grupos, erros), StringComparer.Ordinal);
        if (coleta.Itens is null)
            recusados.UnionWith(contexto.DadosDasRegras.Where(static par => ConferenciaNoCatalogo.EhColetavel(par.Value)).Select(static par => par.Key));
        return recusados;
    }

    internal static IReadOnlySet<string> DadosRecusados(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<DadoColetado> aceitos,
        IReadOnlyList<GrupoColetadoInput> gruposEnviados, IReadOnlyList<GrupoColetado> gruposAceitos, IEnumerable<FieldError> erros) =>
        new HashSet<string>(CodigosRecusados(enviados, aceitos, gruposEnviados, gruposAceitos).Concat(DadosDesconhecidos(erros)), StringComparer.Ordinal);

    private static IEnumerable<string> CodigosRecusados(IReadOnlyList<DadoColetadoInput> itensEnviados, IReadOnlyList<DadoColetado> itensAceitos,
        IReadOnlyList<GrupoColetadoInput> gruposEnviados, IReadOnlyList<GrupoColetado> gruposAceitos)
    {
        HashSet<string> itens = [.. CodigosComRecusa(itensEnviados.Select(static i => i.DadoCodigo), itensAceitos.Select(static i => i.DadoCodigo))];
        HashSet<string> grupos = [.. CodigosComRecusa(gruposEnviados.Select(static g => g.Codigo), gruposAceitos.Select(static g => g.Codigo))];
        return itens.Concat(grupos).Concat(CodigosComRecusa(
            gruposEnviados.SelectMany(static g => (g.Subitens ?? []).Select(static i => i.DadoCodigo)),
            gruposAceitos.SelectMany(static g => g.Subitens.Select(static i => i.DadoCodigo))));
    }

    private static IEnumerable<string> DadosDesconhecidos(IEnumerable<FieldError> erros) =>
        erros.Where(static e => e.Error.Code == PredicadoDnfErrorCodes.DadoDesconhecido).Select(static e => e.Origem).OfType<string>();

    private static IEnumerable<string> CodigosComRecusa(IEnumerable<string?> enviados, IEnumerable<string> aceitos) =>
        enviados.OfType<string>().GroupBy(static codigo => codigo, StringComparer.Ordinal)
            .Where(grupo => grupo.Count() > aceitos.Count(codigo => codigo == grupo.Key)).Select(static grupo => grupo.Key);

    internal static List<FieldError> RecusasDoVinculoNovo(ProcessoSeletivo processo, ContextoDoCatalogo contexto, ItensLidos itens, GruposLidos grupos) =>
        [.. ConferenciaDeVinculoNovo.Conferir(
            contexto.Dados,
            ReferenciasVivas.Vinculos(processo.Declaracao()),
            VinculosDeDados.De(
                itens.CodigosEnviados.Concat(grupos.CodigosEnviados),
                itens.CondicoesLidas.Concat(grupos.CondicoesLidas).Select(static c => (c.Dado, c.Valor)))).Errors];

}

/// <summary>Os itens e grupos resolvidos e as recusas da leitura.</summary>
internal sealed record ColetaResolvida(List<DadoColetado> Dados, List<GrupoColetado> Grupos, List<FieldError> Erros, CatalogoDosDadosCitados Catalogo, IReadOnlySet<string> CodigosRecusados, IReadOnlyList<Impedimento?> Impedimentos, IndicesDasPartesAceitas IndicesAceitos);

internal sealed record IndicesDasPartesAceitas(IReadOnlyList<int> Itens, IReadOnlyList<IndicesDoGrupo> Grupos)
{
    internal PosicoesEnviadas Filtrar(PosicoesEnviadas enviadas) =>
        PosicoesEnviadas.DasOcorrencias(
            [.. enviadas.Itens.Where(p => Itens.Contains(p.Indice))],
            [.. enviadas.Grupos.Where(p => Grupos.Any(g => g.Indice == p.Indice))],
            [.. enviadas.SubitensPorPosicao.Select(CamposAceitos)]);

    private IReadOnlyList<OcorrenciaEnviada> CamposAceitos(IReadOnlyList<OcorrenciaEnviada> campos, int indice)
    {
        IReadOnlyList<int>? aceitos = Grupos.FirstOrDefault(g => g.Indice == indice)?.Campos;
        return [.. campos.Where(p => aceitos?.Contains(p.Indice) == true)];
    }
}
