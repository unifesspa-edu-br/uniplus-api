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
/// mudar o processo: para os itens de forma válida, a coletabilidade (só se coleta dado
/// declarado com vínculo de campo) e a semântica das regras (operador × domínio × valor do dado
/// citado, contra a oferta do próprio processo para os domínios dinâmicos). A validação estrutural
/// do grafo e o guard de mutação são do agregado.
/// </summary>
internal static class EscritaDosItens
{
    /// <summary>
    /// Os grupos conferidos contra o catálogo, acumulando tudo no mesmo lote (ADR-0125): os campos
    /// como os itens, mas coletando dado de membro; a semântica da exibição e da obrigatoriedade
    /// do grupo e a recusa de dado calculado de atributo, sempre que as regras tiverem forma. O
    /// grupo só é montado quando nada dele foi recusado.
    /// </summary>
    public static (List<GrupoColetado> Grupos, List<FieldError> Erros) ResolverGrupos(GruposLidos lidos, ContextoDoCatalogo contexto)
    {
        (List<GrupoColetado> grupos, List<FieldError> erros, _) = ResolverGruposComPosicoes(lidos, contexto);
        return (grupos, erros);
    }

    internal static (List<GrupoColetado> Grupos, List<FieldError> Erros, List<int> Indices) ResolverGruposComPosicoes(
        GruposLidos lidos, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(lidos);
        ArgumentNullException.ThrowIfNull(contexto);
        List<(int Indice, (GrupoColetado? Grupo, List<FieldError> Erros) Resultado)> resolvidos = lidos.Grupos.Select((grupo, indice) => (Indice: indice, Resultado: ResolverGrupo(grupo, $"grupos[{indice}]", contexto))).ToList();
        return ([.. resolvidos.Select(static r => r.Resultado.Grupo).OfType<GrupoColetado>()],
            [.. lidos.Erros, .. resolvidos.SelectMany(static r => r.Resultado.Erros)],
            [.. resolvidos.Where(static r => r.Resultado.Grupo is not null).Select(static r => r.Indice)]);
    }

    private static (GrupoColetado? Grupo, List<FieldError> Erros) ResolverGrupo(GrupoLido lido, string caminho, ContextoDoCatalogo contexto)
    {
        (List<DadoColetado> campos, List<FieldError> dosCampos) = Resolver(lido.Campos with { Erros = [] }, contexto, $"{caminho}.subitens", campoDeGrupo: true);
        if (lido.Configuracao is not { } configuracao)
        {
            return (null, dosCampos);
        }

        List<FieldError> doGrupo = [.. ConferenciaDoItemNoCatalogo.DoGrupo(configuracao, contexto).Select(erro => erro.NoCaminhoDe(caminho))];
        bool recusado = lido.Ocorrencias is null || doGrupo.Count > 0 || !lido.FormaValida || dosCampos.Count > 0 || lido.Campos.Erros.Count > 0;
        return (recusado ? null : CriarGrupo(lido, lido.Ocorrencias!, configuracao, campos), [.. doGrupo, .. dosCampos]);
    }

    // A forma do grupo e a identificação do candidato já foram conferidas na leitura; a fábrica as
    // repete e devolve o grupo.
    private static GrupoColetado CriarGrupo(GrupoLido lido, OcorrenciasDoGrupo ocorrencias, ExibicaoEObrigatoriedade configuracao, List<DadoColetado> campos) =>
        GrupoColetado.Criar(lido.Entrada.Codigo, lido.Entrada.Ordem, lido.Entrada.PaginaCodigo, lido.Entrada.Rotulo, ocorrencias, configuracao, campos).Value!;

    /// <summary>
    /// Os itens de forma válida conferidos contra o catálogo, com as recusas da forma e da semântica
    /// no mesmo lote. O campo de grupo coleta dado de membro; o item, dado do candidato.
    /// </summary>
    public static (List<DadoColetado> Itens, List<FieldError> Erros) Resolver(
        ItensLidos lidos, ContextoDoCatalogo contexto, string caminho = "itens", bool campoDeGrupo = false)
    {
        (List<DadoColetado> itens, List<FieldError> erros, _) = ResolverComPosicoes(lidos, contexto, caminho, campoDeGrupo);
        return (itens, erros);
    }

    internal static (List<DadoColetado> Itens, List<FieldError> Erros, List<int> Indices) ResolverComPosicoes(
        ItensLidos lidos, ContextoDoCatalogo contexto, string caminho, bool campoDeGrupo)
    {
        ArgumentNullException.ThrowIfNull(lidos);
        ArgumentNullException.ThrowIfNull(contexto);
        List<(int indice, Result<DadoColetado> Dado)> resolvidos = lidos.Itens.Select((item, indice) => (indice, item))
            .Where(static par => par.item.Configuracao is not null)
            .Select(par => (par.indice, Dado: ResolverDado(par.item.Entrada, par.item.Configuracao!, contexto, campoDeGrupo))).ToList();
        return ([.. resolvidos.Where(static r => r.Dado.IsSuccess).Select(static r => r.Dado.Value!)],
            [.. lidos.Erros, .. resolvidos.Where(static r => r.Dado.IsFailure).SelectMany(r => r.Dado.Errors.Select(erro => erro.NoCaminhoDe($"{caminho}[{r.indice}]")))],
            [.. resolvidos.Where(static r => r.Dado.IsSuccess).Select(static r => r.indice)]);
    }

    private static Result<DadoColetado> ResolverDado(DadoColetadoInput input, ConfiguracaoDoItem configuracao, ContextoDoCatalogo contexto, bool campoDeGrupo)
    {
        Result<DadoCandidatoView> dado = DadoColetavelNoCampo(input, configuracao.TipoDeCampo, contexto, campoDeGrupo);
        if (dado.IsFailure)
        {
            return Result<DadoColetado>.ValidationFailure(dado.Errors);
        }

        (RegrasDoCampo regras, List<FieldError> erros) = ConferirSemanticaDasRegras(input, dado.Value!, configuracao, contexto);
        Result<DadoColetado> item = CriarComAsCopiasDoCatalogo(input, configuracao.TipoDeCampo, regras, dado.Value!);
        return erros.Count == 0
            ? item
            : Result<DadoColetado>.ValidationFailure([.. erros, .. item.IsFailure ? item.Errors : []]);
    }

    /// <summary>
    /// O dado que o campo coleta, do catálogo: o item coleta dado declarado do próprio candidato; o
    /// campo de grupo, dado declarado de membro, e derivados e calculados não se respondem. O tipo
    /// de campo tem de ser coerente com o dado.
    /// </summary>
    private static Result<DadoCandidatoView> DadoColetavelNoCampo(
        DadoColetadoInput input, TipoDeCampo tipoDeCampo, ContextoDoCatalogo contexto, bool campoDeGrupo)
    {
        DomainError? naoColetavel = campoDeGrupo
            ? ConferenciaNoCatalogo.DadoDoSubitem(input.DadoCodigo, contexto.DadosDasRegras)
            : ConferenciaNoCatalogo.DadoDoItem(input.DadoCodigo, contexto.DadosDasRegras);
        if (naoColetavel is not null)
        {
            return Result<DadoCandidatoView>.ValidationFailure([new("dadoCodigo", naoColetavel)]);
        }

        DadoCandidatoView dado = contexto.Dados[input.DadoCodigo];
        return ConferenciaDoItemNoCatalogo.Coerencia(dado, tipoDeCampo) is { } incoerencia
            ? Result<DadoCandidatoView>.ValidationFailure([new($"{DadoColetadoInput.CaminhoDaApresentacao}.tipoDeCampo", incoerencia)])
            : Result<DadoCandidatoView>.Success(dado);
    }

    /// <summary>
    /// A exibição lida da entrada e a semântica de todas as regras do item contra o catálogo. Devolve
    /// as regras com que o item é criado — sem a exibição, quando ela foi recusada, para que as recusas
    /// do próprio item saiam junto das demais — e todas as recusas.
    /// </summary>
    private static (RegrasDoCampo Regras, List<FieldError> Erros) ConferirSemanticaDasRegras(
        DadoColetadoInput input, DadoCandidatoView dado, ConfiguracaoDoItem configuracao, ContextoDoCatalogo contexto)
    {
        Result<PredicadoDnf?> exibicao = EntradaDeRegras.Predicado(input.Regras?.Exibicao);
        RegrasDoCampo lidas = configuracao.RegrasComExibicao(exibicao.IsSuccess ? exibicao.Value : null);
        List<FieldError> erros =
        [
            .. exibicao.Errors.Select(static e => e.NoCaminhoDoItem(ConferenciaDoItemNoCatalogo.CaminhoDaExibicao)),
            .. ConferenciaDoItemNoCatalogo.Semantica(dado, configuracao.TipoDeCampo, lidas, contexto),
        ];
        bool exibicaoRecusada = erros.Any(static e => e.Field is { } campo && campo.StartsWith(ConferenciaDoItemNoCatalogo.CaminhoDaExibicao, StringComparison.Ordinal));
        return (exibicaoRecusada ? configuracao.RegrasComExibicao(null) : lidas, erros);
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
