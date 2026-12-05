namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O que a versão congela dos dados coletados: o metadado dos dados citados, os valores que o candidato pode escolher, a
/// operação dos agregados e a definição avaliável. As conferências acumulam, na ordem: a coletabilidade, o
/// metadado, os valores, o eixo trocado e a definição. Cada dado coletado que o catálogo não deixa coletar é uma causa
/// própria, e as demais conferências seguem sobre os dados que ainda se coletam. O eixo trocado se compara sobre o que
/// resolveu: o dado que o catálogo não tem ou não deixa coletar já é causa própria e sai da comparação, e os demais seguem
/// comparados. A definição, as conferências de gatilho e as de elegibilidade só se avaliam com todos os dados coletáveis e os
/// valores resolvidos, porque pressupõem isso e repetiriam a causa.
/// </summary>
internal sealed record DadosConferidos(
    IReadOnlyDictionary<string, MetadadoDadoCongelado>? Metadados,
    IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>? Valores,
    IReadOnlyList<DefinicaoAgregado>? Agregados,
    DefinicaoAvaliavel? Avaliavel,
    IReadOnlyList<FieldError> Causas);

public static class ConferenciaDosDadosDaVersao
{
    internal static DadosConferidos Conferir(ProcessoSeletivo processo, LeiturasDoCongelamento lidos)
    {
        IReadOnlyList<ItemNoDocumento> naoColetaveis = ConferenciaDeColetabilidadeDeDados.NaoColetaveis(processo, lidos.Catalogo.PorCodigo);
        HashSet<string> excluidos = [.. naoColetaveis.Select(static n => n.Item.DadoCodigo)];
        Resolucao resolucao = new(
            naoColetaveis.Count == 0
                ? ConferenciaDosDadosAoCongelar.Conferir(processo, lidos.Catalogo.PorCodigo, lidos.Cadastros)
                : ResolvedorMetadadosDadosCongelados.Resolver(processo, lidos.Catalogo.PorCodigo, excluidos),
            ResolvedorValoresSelecionaveisCongelados.Resolver(processo, lidos.Catalogo.PorCodigo, excluidos),
            excluidos);

        return Reunir(processo, lidos, naoColetaveis, resolucao);
    }

    private static DadosConferidos Reunir(
        ProcessoSeletivo processo, LeiturasDoCongelamento lidos, IReadOnlyList<ItemNoDocumento> naoColetaveis, Resolucao resolucao)
    {
        IReadOnlyList<DefinicaoAgregado> agregados = AgregadosDosDadosColetaveis(processo, lidos, resolucao.Excluidos);
        Result<DefinicaoAvaliavel>? avaliavel = naoColetaveis.Count == 0 && resolucao.Valores.IsSuccess
            ? DefinicaoAvaliavelDoProcesso.DaConfiguracaoViva(processo, lidos.Catalogo.Dados, lidos.Catalogo.DescricoesDasModalidades)
            : null;
        IEnumerable<FieldError> eixo = EixoTrocado(processo, lidos, resolucao, agregados);

        return new DadosConferidos(
            resolucao.Metadados.Value, resolucao.Valores.Value, agregados, avaliavel?.Value, Causas(naoColetaveis, resolucao, eixo, avaliavel));
    }

    private static IReadOnlyList<FieldError> Causas(
        IReadOnlyList<ItemNoDocumento> naoColetaveis, Resolucao resolucao, IEnumerable<FieldError> eixo, Result<DefinicaoAvaliavel>? avaliavel) =>
    [
        .. ConferenciaDeColetabilidadeDeDados.Recusas(naoColetaveis),
        .. resolucao.Metadados.Errors,
        .. resolucao.Valores.Errors,
        .. eixo,
        .. avaliavel?.Errors ?? [],
    ];

    private static IReadOnlyList<DefinicaoAgregado> AgregadosDosDadosColetaveis(
        ProcessoSeletivo processo, LeiturasDoCongelamento lidos, IReadOnlySet<string> excluidos) =>
        [.. DefinicaoAvaliavelDoProcesso.AgregadosDosGrupos(processo.GruposColetados, lidos.Catalogo.PorCodigo).Where(a => !excluidos.Contains(a.DadoDeMembro))];

    private sealed record Resolucao(
        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> Metadados,
        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> Valores,
        IReadOnlySet<string> Excluidos);

    // Compara os itens já recopiados, o metadado dos gatilhos e a operação dos agregados que a versão congelaria:
    // o dado já coletado não os troca (UNI-REQ-0144). Cada comparação roda sobre o que se pôde resolver: o
    // dado que o catálogo não tem ou não deixa coletar já é causa própria e fica fora, e os demais continuam comparados.
    private static IEnumerable<FieldError> EixoTrocado(
        ProcessoSeletivo processo,
        LeiturasDoCongelamento lidos,
        Resolucao resolucao,
        IReadOnlyList<DefinicaoAgregado> agregados) =>
        DaVersaoPublicada(lidos, ItensComparaveis(processo, resolucao), MetadadosComparaveis(processo, lidos, resolucao), agregados);

    private static IReadOnlyDictionary<string, MetadadoDadoCongelado>? MetadadosComparaveis(
        ProcessoSeletivo processo, LeiturasDoCongelamento lidos, Resolucao resolucao)
    {
        if (resolucao.Metadados.IsSuccess)
        {
            return resolucao.Metadados.Value;
        }

        HashSet<string> semOsAusentes = [.. resolucao.Excluidos, .. DadosCitadosAusentesDoCatalogo(processo, lidos)];

        return ResolvedorMetadadosDadosCongelados.Resolver(processo, lidos.Catalogo.PorCodigo, semOsAusentes).Value;
    }

    private static IEnumerable<string> DadosCitadosAusentesDoCatalogo(ProcessoSeletivo processo, LeiturasDoCongelamento lidos) =>
        processo.DocumentosExigidos
            .SelectMany(static d => d.Condicoes)
            .Select(static c => c.Dado)
            .Where(dado => !lidos.Catalogo.PorCodigo.ContainsKey(dado));

    // A declaração tirada da raiz tem origem identidade: a posição canônica é a posição do documento atual.
    private static IEnumerable<ItemNoDocumento> ItensComparaveis(ProcessoSeletivo processo, Resolucao resolucao) =>
        ItensDoFormularioNoDocumento.EmOrdemDoDocumento(processo).Where(item => !resolucao.Excluidos.Contains(item.Item.DadoCodigo));

    private static IReadOnlyList<FieldError> DaVersaoPublicada(
        LeiturasDoCongelamento lidos, IEnumerable<ItemNoDocumento> itens, IReadOnlyDictionary<string, MetadadoDadoCongelado>? metadados, IReadOnlyList<DefinicaoAgregado> agregados) =>
        lidos.Recopiado.Publicadas is { } publicadas
            ? ConferenciaDosEixosDosDadosColetados.Conferir(publicadas, itens, metadados, agregados)
            : [];
}
