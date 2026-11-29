namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A declaração de procedimentos de recurso conferida contra o lugar da janela: regra do rol, tipo de decisão que o
/// lugar declara, alvo que existe, e a coerência entre as declarações. As recusas se acumulam por posição de entrada
/// (<c>{campo}[i]</c>) e a conferência não altera nada. O dado que a leitura recusou não é conferido aqui: a recusa dele é
/// a da leitura.
/// </summary>
public static class ConferenciaDosProcedimentosDeRecurso
{
    public const string Campo = "procedimentosDeRecurso";

    public static IReadOnlyList<FieldError> Faltas(
        IReadOnlyList<ProcedimentoDeRecursoInformado> informados,
        ContextoDosProcedimentosDeRecurso contexto,
        CodigosDoProcedimentoDeRecurso codigos,
        string campo = Campo)
    {
        ArgumentNullException.ThrowIfNull(informados);
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(codigos);

        return [.. Enumerable.Range(0, informados.Count).SelectMany(posicao =>
            FaltasDaPosicao(informados, posicao, contexto, codigos, $"{campo}[{posicao}]"))];
    }

    /// <summary>
    /// Só a coerência da declaração, sem o lugar da janela: a mesma matéria repetida e o tipo coberto com e sem alvo.
    /// É o que se pode provar de uma declaração que volta do envelope congelado, em que o lugar já foi conferido na
    /// gravação e não se reinterpreta contra o que a fase ou a etapa declaram hoje.
    /// </summary>
    public static IReadOnlyList<FieldError> FaltasDeCoerencia(
        IReadOnlyList<ProcedimentoDeRecursoDeclarado> declarados, CodigosDoProcedimentoDeRecurso codigos, string campo = Campo)
    {
        ArgumentNullException.ThrowIfNull(declarados);
        ArgumentNullException.ThrowIfNull(codigos);

        ProcedimentoDeRecursoInformado[] informados = [.. declarados.Select(ProcedimentoDeRecursoInformado.Aceito)];
        return [.. Enumerable.Range(0, informados.Length)
            .Select(posicao => FaltaDeCoerencia(informados, posicao, codigos, $"{campo}[{posicao}]"))
            .OfType<FieldError>()];
    }

    private static IEnumerable<FieldError> FaltasDaPosicao(
        IReadOnlyList<ProcedimentoDeRecursoInformado> informados,
        int posicao,
        ContextoDosProcedimentosDeRecurso contexto,
        CodigosDoProcedimentoDeRecurso codigos,
        string campo)
    {
        ProcedimentoDeRecursoInformado atual = informados[posicao];
        FieldError?[] faltas =
        [
            FaltaDoTipo(atual, contexto, codigos, campo),
            FaltaDoAlvo(atual, contexto, codigos, campo),
            FaltaDaRegra(atual, codigos, campo),
            FaltaDeCoerencia(informados, posicao, codigos, campo),
        ];

        return faltas.OfType<FieldError>();
    }

    private static FieldError? FaltaDaRegra(ProcedimentoDeRecursoInformado procedimento, CodigosDoProcedimentoDeRecurso codigos, string campo) =>
        procedimento.Regra is not { } regra || CatalogoDe<RegraDeProcedimentoDoRecurso>.TentarObter(regra.Codigo, out _)
            ? null
            : new FieldError($"{campo}.regra", ProcedimentoForaDoCatalogo(codigos));

    /// <summary>
    /// A recusa da regra que não é um procedimento de recurso do catálogo, a mesma para quem grava a declaração, a confere e a lê
    /// do documento; lista os procedimentos aceitos e não repete o que foi escrito.
    /// </summary>
    public static DomainError ProcedimentoForaDoCatalogo(CodigosDoProcedimentoDeRecurso codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);

        return new(
            codigos.Desconhecido,
            $"O procedimento de recurso informado, ou a versão dele, não consta do catálogo. Procedimentos aceitos: {string.Join(", ", CatalogoDe<RegraDeProcedimentoDoRecurso>.Todos().Select(static item => item.Codigo))}.");
    }

    private static FieldError? FaltaDoTipo(
        ProcedimentoDeRecursoInformado procedimento, ContextoDosProcedimentosDeRecurso contexto, CodigosDoProcedimentoDeRecurso codigos, string campo) =>
        procedimento.TipoDeDecisao is not { } tipo || contexto.TiposDeDecisaoDoLugar is not { } tipos || tipos.Contains(tipo)
            ? null
            : new FieldError($"{campo}.tipoDeDecisao", new DomainError(
                codigos.ParaDecisaoNaoDeclarada,
                "O tipo de decisão não é declarado por quem produz a decisão recorrida; declare o tipo na fase ou na etapa antes do procedimento."));

    private static FieldError? FaltaDoAlvo(
        ProcedimentoDeRecursoInformado procedimento, ContextoDosProcedimentosDeRecurso contexto, CodigosDoProcedimentoDeRecurso codigos, string campo) =>
        procedimento.Alvo is not { } alvo || AlvoExiste(alvo, contexto)
            ? null
            : new FieldError($"{campo}.alvo", AlvoInexistente(codigos));

    /// <summary>A recusa do alvo que não existe na declaração conferida pela tela; não repete o que foi escrito.</summary>
    private static DomainError AlvoInexistente(CodigosDoProcedimentoDeRecurso codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);

        return new(
            codigos.AlvoInexistente,
            "O alvo do procedimento não existe: o item de avaliação deve ser da etapa que produz a decisão e a área do ENEM deve ser de um processo que importa a nota do ENEM.");
    }

    private static bool AlvoExiste(AlvoDoProcedimentoDeRecurso alvo, ContextoDosProcedimentosDeRecurso contexto) => alvo.Tipo switch
    {
        TipoDeAlvoDoProcedimentoDeRecurso.ItemDeAvaliacao =>
            Guid.TryParseExact(alvo.Valor, "D", out Guid id) && contexto.ItensDeAvaliacao.Contains(id),
        TipoDeAlvoDoProcedimentoDeRecurso.AreaDoEnem =>
            contexto.ProcessoTemNotaDoEnem && AreaDoEnem.Todas.Contains(alvo.Valor, StringComparer.Ordinal),
        _ => false,
    };

    /// <summary>
    /// A coerência da declaração na posição com as anteriores: a mesma matéria repetida é duplicada; o tipo coberto
    /// por declaração sem alvo e por declaração com alvo é conflitante. Só a posição que fecha o par é recusada. Só entram
    /// as declarações de matéria conhecida: com o tipo ou o alvo recusado, não se sabe o que cobrem.
    /// </summary>
    private static FieldError? FaltaDeCoerencia(
        IReadOnlyList<ProcedimentoDeRecursoInformado> informados, int posicao, CodigosDoProcedimentoDeRecurso codigos, string campo)
    {
        ProcedimentoDeRecursoInformado atual = informados[posicao];
        if (!atual.MateriaConhecida)
        {
            return null;
        }

        List<ProcedimentoDeRecursoInformado> anteriores =
            [.. informados.Take(posicao).Where(p => p.MateriaConhecida && p.TipoDeDecisao == atual.TipoDeDecisao)];
        return anteriores.Exists(atual.CobreAMesmaMateria)
            ? new FieldError(campo, Duplicado(codigos, atual.TipoDeDecisao!.Value))
            : anteriores.Exists(p => (p.Alvo is null) != (atual.Alvo is null))
                ? new FieldError(campo, Conflitante(codigos, atual.TipoDeDecisao!.Value))
                : null;
    }

    private static DomainError Duplicado(CodigosDoProcedimentoDeRecurso codigos, TipoMotivoDeDecisao tipo) => new(
        codigos.Duplicado, $"A matéria do tipo '{tipo.Codigo()}' já tem procedimento declarado; cada matéria tem um único procedimento.");

    private static DomainError Conflitante(CodigosDoProcedimentoDeRecurso codigos, TipoMotivoDeDecisao tipo) => new(
        codigos.Conflitante, $"O tipo '{tipo.Codigo()}' tem procedimento sem alvo e com alvo ao mesmo tempo; declare um para o tipo inteiro ou um por alvo.");
}
