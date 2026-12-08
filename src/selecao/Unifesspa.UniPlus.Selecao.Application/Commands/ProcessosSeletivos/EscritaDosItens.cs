namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A resolução contra o catálogo dos itens e dos grupos do formulário do processo, já lidos pela forma, sem ler nem
/// mudar o processo: a coletabilidade (só se coleta dado
/// declarado com vínculo de campo) e a semântica das regras (operador × domínio × valor do dado
/// citado, contra a oferta do próprio processo para os domínios dinâmicos). A validação estrutural
/// do grafo e o guard de mutação são do agregado.
/// </summary>
internal static class EscritaDosItens
{
    /// <summary>
    /// Os grupos conferidos contra o catálogo, acumulando tudo no mesmo lote (ADR-0125): os campos
    /// como os itens, mas coletando dado de membro; a semântica da exibição e da obrigatoriedade
    /// do grupo e a recusa de dado calculado de atributo, inclusive com regras parcialmente lidas. O
    /// grupo montável segue para a conferência mesmo quando algum campo foi recusado.
    /// </summary>
    public static (List<GrupoColetado> Grupos, List<FieldError> Erros, List<IndicesDoGrupo> Indices) ResolverGrupos(
        GruposLidos lidos, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(lidos);
        ArgumentNullException.ThrowIfNull(contexto);
        var resolvidos = lidos.Grupos.Select((grupo, indice) => (Indice: indice, Resultado: ResolverGrupo(grupo, $"grupos[{indice}]", contexto))).ToList();
        return ([.. resolvidos.Select(static r => r.Resultado.Grupo).OfType<GrupoColetado>()],
            [.. lidos.Erros, .. resolvidos.SelectMany(static r => r.Resultado.Erros)],
            [.. resolvidos.Where(static r => r.Resultado.Grupo is not null).Select(static r => new IndicesDoGrupo(r.Indice, r.Resultado.Indices))]);
    }

    private static (GrupoColetado? Grupo, List<FieldError> Erros, List<int> Indices) ResolverGrupo(GrupoLido lido, string caminho, ContextoDoCatalogo contexto)
    {
        (List<DadoColetado> campos, List<FieldError> dosCampos, List<int> indices) = Resolver(lido.Campos with { Erros = [] }, contexto, $"{caminho}.subitens", campoDeGrupo: true);
        List<FieldError> doGrupo = [.. ConferenciaDoItemNoCatalogo.DoGrupo(lido.Regras.Exibicao, lido.Regras.PredicadoDaObrigatoriedade, contexto)
            .Select(erro => erro.NoCaminhoDe(caminho))];
        Result<GrupoColetado>? grupo = lido.Ocorrencias is null || !lido.FormaValida || campos.Count == 0 || lido.Configuracao is not { } configuracao
            ? null : CriarGrupo(lido, lido.Ocorrencias, configuracao, campos);
        return (grupo?.IsSuccess == true ? grupo.Value : null, [.. doGrupo, .. dosCampos], indices);
    }

    // A forma do grupo e a identificação do candidato já foram conferidas na leitura; a fábrica as
    // repete e devolve o grupo.
    private static Result<GrupoColetado> CriarGrupo(GrupoLido lido, OcorrenciasDoGrupo ocorrencias, ExibicaoEObrigatoriedade configuracao, List<DadoColetado> campos) =>
        GrupoColetado.Criar(lido.Entrada.Codigo, lido.Entrada.Ordem, lido.Entrada.PaginaCodigo, lido.Entrada.Rotulo, ocorrencias, configuracao, campos);

    /// <summary>
    /// Os itens conferidos contra o catálogo, com as recusas da forma e da semântica
    /// no mesmo lote. O campo de grupo coleta dado de membro; o item, dado do candidato.
    /// </summary>
    public static (List<DadoColetado> Itens, List<FieldError> Erros, List<int> Indices) Resolver(
        ItensLidos lidos, ContextoDoCatalogo contexto, string caminho = "itens", bool campoDeGrupo = false)
    {
        ArgumentNullException.ThrowIfNull(lidos);
        ArgumentNullException.ThrowIfNull(contexto);
        List<(int indice, (DadoColetado? Dado, List<FieldError> Erros) Resultado)> resolvidos = lidos.Itens.Select((item, indice) => (indice, item))
            .Select(par => (par.indice, Resultado: ResolverDado(par.item, contexto, campoDeGrupo))).ToList();
        return ([.. resolvidos.Select(static r => r.Resultado.Dado).OfType<DadoColetado>()],
            [.. lidos.Erros, .. resolvidos.SelectMany(r => r.Resultado.Erros.Select(erro => erro.NoCaminhoDe($"{caminho}[{r.indice}]")))],
            [.. resolvidos.Where(static r => r.Resultado.Dado is not null).Select(static r => r.indice)]);
    }

    private static (DadoColetado? Dado, List<FieldError> Erros) ResolverDado(
        ItemLido lido, ContextoDoCatalogo contexto, bool campoDeGrupo)
    {
        List<FieldError> erros = [];
        DadoCandidatoView? dado = ConferirDado(lido, contexto, campoDeGrupo, erros);
        bool dadoAceito = erros.Count == 0;
        erros.InsertRange(0, lido.Configuracao is null ? [] : lido.RecusasDaExibicao);
        erros.AddRange(ConferenciaDoItemNoCatalogo.Semantica(dado, lido.Tipo, lido.Regras, contexto));
        if (!dadoAceito || dado is null || lido.Configuracao is not { } configuracao)
        {
            return (null, erros);
        }

        RegrasDoCampo regras = configuracao.RegrasComExibicao(lido.Regras.Exibicao);
        Result<DadoColetado> item = CriarComAsCopiasDoCatalogo(lido.Entrada, configuracao.TipoDeCampo, regras, dado);
        return (item.IsSuccess ? item.Value : null, [.. erros, .. item.Errors]);
    }

    private static DadoCandidatoView? ConferirDado(
        ItemLido lido, ContextoDoCatalogo contexto, bool campoDeGrupo, List<FieldError> erros)
    {
        string codigo = lido.Entrada.DadoCodigo;
        if (!FormaDoItem.CodigoDoDadoTemFormaAceita(codigo))
        {
            return null;
        }

        ConferirColetabilidade(codigo, contexto, campoDeGrupo, erros);
        contexto.Dados.TryGetValue(codigo, out DadoCandidatoView? dado);
        if (dado is not null && lido.Tipo is { } tipo && ConferenciaDoItemNoCatalogo.Coerencia(dado, tipo) is { } incoerencia)
        {
            erros.Add(new($"{DadoColetadoInput.CaminhoDaApresentacao}.tipoDeCampo", incoerencia));
        }

        return dado;
    }

    private static void ConferirColetabilidade(string codigo, ContextoDoCatalogo contexto, bool campoDeGrupo, List<FieldError> erros)
    {
        DomainError? recusa = campoDeGrupo
            ? ConferenciaNoCatalogo.DadoDoSubitem(codigo, contexto.DadosDasRegras)
            : ConferenciaNoCatalogo.DadoDoItem(codigo, contexto.DadosDasRegras);
        if (recusa is not null)
        {
            erros.Add(new("dadoCodigo", recusa));
        }
    }

    /// <summary>
    /// O item criado com as cópias tiradas do catálogo, sem conferir as regras contra o catálogo. As recusas do próprio item
    /// (coerência das restrições com o campo, autorreferência, ajuda) saem no resultado.
    /// </summary>
    internal static Result<DadoColetado> CriarComAsCopiasDoCatalogo(
        DadoColetadoInput input, TipoDeCampo tipoDeCampo, RegrasDoCampo regras, DadoCandidatoView dado) =>
        DadoColetado.Criar(
            input.DadoCodigo,
            input.Ordem,
            input.PaginaCodigo,
            EntradaDeRegras.Apresentacao(input.Apresentacao, tipoDeCampo),
            regras,
            VocabularioDeDados.CopiaNoCatalogo(dado));
}

internal sealed record IndicesDoGrupo(int Indice, List<int> Campos);
