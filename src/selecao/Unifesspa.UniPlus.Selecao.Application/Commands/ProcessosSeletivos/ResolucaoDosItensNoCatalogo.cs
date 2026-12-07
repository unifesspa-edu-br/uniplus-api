namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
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
        (List<DadoColetado> dados, List<FieldError> erros, List<int> indicesDosItens) = EscritaDosItens.ResolverComPosicoes(itensLidos, contexto, "itens", false);
        (List<GrupoColetado> grupos, List<FieldError> errosDosGrupos, List<int> indicesDosGrupos) = EscritaDosItens.ResolverGruposComPosicoes(gruposLidos, contexto);
        List<FieldError> vinculoNovo = RecusasDoVinculoNovo(processo, contexto, itensLidos, gruposLidos);
        return new ColetaResolvida(dados, grupos, [.. erros, .. errosDosGrupos, .. coleta.RecusasDaSecao, .. vinculoNovo], CatalogoDosDadosCitadosDoVivo.De(contexto.Dados.Values),
            new HashSet<string>(CodigosRecusados(coleta.Itens ?? [], dados, coleta.Grupos, grupos)
                .Concat(DadosDesconhecidos(erros.Concat(errosDosGrupos))), StringComparer.Ordinal),
            [.. itensLidos.Itens.Select(static item => item.Configuracao?.Impedimento)], (indicesDosItens, indicesDosGrupos));
    }

    internal static IEnumerable<string> CodigosRecusados(IReadOnlyList<DadoColetadoInput> itensEnviados, IReadOnlyList<DadoColetado> itensAceitos,
        IReadOnlyList<GrupoColetadoInput> gruposEnviados, IReadOnlyList<GrupoColetado> gruposAceitos)
    {
        HashSet<string> itens = [.. CodigosComRecusa(itensEnviados.Select(static i => i.DadoCodigo), itensAceitos.Select(static i => i.DadoCodigo))];
        HashSet<string> grupos = [.. CodigosComRecusa(gruposEnviados.Select(static g => g.Codigo), gruposAceitos.Select(static g => g.Codigo))];
        return itens.Concat(grupos).Concat(CodigosComRecusa(
            gruposEnviados.SelectMany(static g => (g.Subitens ?? []).Select(static i => i.DadoCodigo)),
            gruposAceitos.SelectMany(static g => g.Subitens.Select(static i => i.DadoCodigo))));
    }

    internal static IEnumerable<string> DadosDesconhecidos(IEnumerable<FieldError> erros) =>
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
internal sealed record ColetaResolvida(List<DadoColetado> Dados, List<GrupoColetado> Grupos, List<FieldError> Erros, CatalogoDosDadosCitados Catalogo, IReadOnlySet<string> CodigosRecusados, IReadOnlyList<Impedimento?> Impedimentos, (IReadOnlyList<int> Itens, IReadOnlyList<int> Grupos) IndicesAceitos);
