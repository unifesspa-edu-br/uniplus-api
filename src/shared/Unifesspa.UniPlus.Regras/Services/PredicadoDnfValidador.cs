namespace Unifesspa.UniPlus.Regras.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Domain service estático que confere um <see cref="PredicadoDnf"/> contra o
/// vocabulário fechado de dados do candidato (ADR-0111): aplica a
/// matriz de compatibilidade operador × domínio e, quando o domínio é
/// categórico estático, o pertencimento do valor ao domínio declarado. Puro —
/// não faz I/O; <paramref name="vocabularioFechado"/> é fornecido já
/// resolvido por quem chama (Application), a partir do leitor cross-módulo do
/// catálogo de dados.
/// </summary>
public static class PredicadoDnfValidador
{
    /// <summary>
    /// Percorre toda condição de toda cláusula do predicado; a primeira
    /// falha interrompe a validação (early-return).
    /// </summary>
    /// <param name="predicado">O predicado a validar.</param>
    /// <param name="vocabularioFechado">O vocabulário fechado de dados, por código.</param>
    /// <param name="dadosColetadosPeloProcesso">
    /// Quando informado, toda condição cujo <c>Dado</c> não pertença a este
    /// conjunto reprova com um erro distinto do de dado desconhecido no
    /// vocabulário. Quando omitido (<see langword="null"/>), esta checagem
    /// adicional não se aplica.
    /// </param>
    /// <param name="dominiosDinamicos">
    /// Domínio dinâmico por dado — obrigatório quando o predicado
    /// cita um dado <see cref="TipoDominioDado.CategoricoDinamico"/> (ex.: <c>MODALIDADE</c>,
    /// <c>CONDICAO_ATENDIMENTO</c>). O chamador (Application) o deriva da oferta do próprio
    /// processo — este validador não sabe de onde vem, só que precisa ser fornecido.
    /// </param>
    public static Result Validar(
        PredicadoDnf predicado,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabularioFechado,
        IReadOnlySet<string>? dadosColetadosPeloProcesso = null,
        IReadOnlyDictionary<string, DominioDeValores>? dominiosDinamicos = null) =>
        ValidarComCausa(predicado, vocabularioFechado, dadosColetadosPeloProcesso, dominiosDinamicos).Resultado;

    /// <summary>
    /// Como <see cref="Validar"/>, e diz também o que causa a recusa: o dado da condição recusada e,
    /// quando a recusa é do valor, o valor. Serve a quem precisa distinguir recusas de causas
    /// diferentes que têm o mesmo código; <see langword="null"/> quando o predicado vale.
    /// </summary>
    public static (Result Resultado, string? Causa, TipoDeValorEsperado? TipoEsperado) ValidarComCausa(
        PredicadoDnf predicado,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabularioFechado,
        IReadOnlySet<string>? dadosColetadosPeloProcesso = null,
        IReadOnlyDictionary<string, DominioDeValores>? dominiosDinamicos = null)
    {
        ArgumentNullException.ThrowIfNull(predicado);
        ArgumentNullException.ThrowIfNull(vocabularioFechado);

        for (int c = 0; c < predicado.Clausulas.Count; c++)
        {
            (Result resultado, string? causa, TipoDeValorEsperado? tipoEsperado) = ValidarClausula(predicado.Clausulas[c], c, vocabularioFechado, dadosColetadosPeloProcesso, dominiosDinamicos);
            if (resultado.IsFailure)
            {
                return (resultado, causa, tipoEsperado);
            }
        }

        return (Result.Success(), null, null);
    }

    private static (Result Resultado, string? Causa, TipoDeValorEsperado? TipoEsperado) ValidarClausula(
        ClausulaDnf clausula, int c, IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario,
        IReadOnlySet<string>? coletados, IReadOnlyDictionary<string, DominioDeValores>? dominios)
    {
        for (int i = 0; i < clausula.Condicoes.Count; i++)
        {
            CondicaoDnf condicao = clausula.Condicoes[i];
            (Result resultado, TipoDeValorEsperado? tipoEsperado) = ValidarCondicao(condicao, vocabulario, coletados, dominios);
            if (resultado.IsFailure)
            {
                string campo = CampoDaRecusa(resultado.Error!.Code);
                return (Result.ValidationFailure([new FieldError(campo, resultado.Error).NoCaminhoDe($"[{c}][{i}]")]), CausaDaRecusa(condicao, resultado.Error.Code), tipoEsperado);
            }
        }

        return (Result.Success(), null, null);
    }

    private static string CampoDaRecusa(string codigo) => codigo switch
    {
        "PredicadoDnf.DadoDesconhecido" or "PredicadoDnf.DadoNaoColetadoPeloProcesso" => CondicaoDnf.CampoDado,
        PredicadoDnfErrorCodes.OperadorIncompativelComDominio => CondicaoDnf.CampoOperador,
        PredicadoDnfErrorCodes.ValorForaDoDominio or PredicadoDnfErrorCodes.ValorIncompativelComTipo => CondicaoDnf.CampoValor,
        _ => "",
    };

    private static string CausaDaRecusa(CondicaoDnf condicao, string codigo) =>
        codigo is PredicadoDnfErrorCodes.ValorForaDoDominio or PredicadoDnfErrorCodes.ValorIncompativelComTipo
            ? $"{condicao.Dado}={condicao.Valor.GetRawText()}"
            : condicao.Dado;

    private static (Result Resultado, TipoDeValorEsperado? TipoEsperado) ValidarCondicao(
        CondicaoDnf condicao,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabularioFechado,
        IReadOnlySet<string>? dadosColetadosPeloProcesso,
        IReadOnlyDictionary<string, DominioDeValores>? dominiosDinamicos)
    {
        if (!vocabularioFechado.TryGetValue(condicao.Dado, out DescritorDadoCandidato? descritor))
        {
            return (Result.Failure(new DomainError(
                PredicadoDnfErrorCodes.DadoDesconhecido,
                $"O dado '{condicao.Dado}' não pertence ao vocabulário fechado.")), null);
        }

        return ValidarCondicaoConhecida(condicao, descritor, dadosColetadosPeloProcesso, dominiosDinamicos);
    }

    private static (Result Resultado, TipoDeValorEsperado? TipoEsperado) ValidarCondicaoConhecida(
        CondicaoDnf condicao, DescritorDadoCandidato descritor, IReadOnlySet<string>? dadosColetadosPeloProcesso,
        IReadOnlyDictionary<string, DominioDeValores>? dominiosDinamicos)
    {
        if (dadosColetadosPeloProcesso is not null && !dadosColetadosPeloProcesso.Contains(condicao.Dado))
        {
            return (Result.Failure(new DomainError(
                "PredicadoDnf.DadoNaoColetadoPeloProcesso",
                $"O dado '{condicao.Dado}' não é coletado por este processo.")), null);
        }

        Result operadorResult = ValidarOperador(condicao, descritor);
        return operadorResult.IsFailure ? (operadorResult, null) : ValidarValor(condicao, descritor, dominiosDinamicos);
    }

    private static Result ValidarOperador(CondicaoDnf condicao, DescritorDadoCandidato descritor) =>
        OperadoresDoDado.Admite(descritor.TipoDominio, condicao.Operador)
            ? Result.Success()
            : Result.Failure(new DomainError(PredicadoDnfErrorCodes.OperadorIncompativelComDominio, MensagemDoOperadorIncompativel(condicao, descritor)));

    private static string MensagemDoOperadorIncompativel(CondicaoDnf condicao, DescritorDadoCandidato descritor)
    {
        string admitidos = string.Join(", ", OperadoresDoDado.Admitidos(descritor.TipoDominio).Select(static o => o.Codigo()));
        return $"O operador {condicao.Operador.Codigo()} não é compatível com o dado '{condicao.Dado}', de domínio {DominioPorExtenso(descritor.TipoDominio)}. "
            + $"Os operadores admitidos são {admitidos}.";
    }

    private static string DominioPorExtenso(TipoDominioDado dominio) => dominio switch
    {
        TipoDominioDado.Booleano => "booleano",
        TipoDominioDado.Numerico => "numérico",
        _ => "categórico",
    };

    private static (Result Resultado, TipoDeValorEsperado? TipoEsperado) ValidarValor(
        CondicaoDnf condicao,
        DescritorDadoCandidato descritor,
        IReadOnlyDictionary<string, DominioDeValores>? dominiosDinamicos) => descritor.TipoDominio switch
        {
            TipoDominioDado.Booleano => ComTipoEsperado(ValidarValorBooleano(condicao), TipoDeValorEsperado.VerdadeiroOuFalso),
            TipoDominioDado.Numerico => ComTipoEsperado(ValidarValorNumerico(condicao), TipoDeValorEsperado.NumeroInteiro),
            TipoDominioDado.CategoricoEstatico => ComTipoEsperado(ValidarValorCategorico(
                condicao, valor => descritor.ValoresDominio!.Contains(valor, StringComparer.Ordinal), ForaDoDominioDeclarado, static valor => valor), TipoCategorico(condicao)),
            TipoDominioDado.CategoricoDinamico => ComTipoEsperado(ValidarValorCategoricoDinamico(condicao, dominiosDinamicos), TipoCategorico(condicao)),
            _ => (Result.Failure(new DomainError(PredicadoDnfErrorCodes.ValorIncompativelComTipo, "Domínio do dado desconhecido.")), null),
        };

    private static TipoDeValorEsperado TipoCategorico(CondicaoDnf condicao) =>
        condicao.Operador is Operador.AlgumDe or Operador.NenhumDe ? TipoDeValorEsperado.ListaDeTextos : TipoDeValorEsperado.Texto;

    private static (Result Resultado, TipoDeValorEsperado? TipoEsperado) ComTipoEsperado(Result resultado, TipoDeValorEsperado tipo) =>
        (resultado, resultado.Error?.Code == PredicadoDnfErrorCodes.ValorIncompativelComTipo ? tipo : null);

    /// <summary>
    /// CA-03 (integridade referencial): o domínio válido de um dado
    /// categórico dinâmico vem do que o PRÓPRIO PROCESSO oferece (modalidades
    /// selecionadas, condições de atendimento ofertadas) — nunca de um catálogo global.
    /// Ausência do dado em <paramref name="dominiosDinamicos"/> é erro do CHAMADOR (nunca
    /// confia silenciosamente), distinto de "valor fora do domínio".
    /// </summary>
    private static Result ValidarValorCategoricoDinamico(
        CondicaoDnf condicao, IReadOnlyDictionary<string, DominioDeValores>? dominiosDinamicos)
    {
        if (dominiosDinamicos is null || !dominiosDinamicos.TryGetValue(condicao.Dado, out DominioDeValores? dominio))
        {
            return Result.Failure(new DomainError(
                "PredicadoDnf.DominioDinamicoNaoFornecido",
                $"O domínio dinâmico do dado '{condicao.Dado}' não foi fornecido — o chamador precisa derivá-lo da oferta do processo."));
        }

        return ValidarValorCategorico(condicao, dominio.Contem, dominio.ForaDoDominio, dominio.Descrever);
    }

    /// <summary>O valor fora dos valores que o catálogo declara para o dado.</summary>
    private const string ForaDoDominioDeclarado = "não pertence ao domínio declarado.";

    private static Result ValidarValorBooleano(CondicaoDnf condicao) =>
        condicao.Valor.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? Result.Success()
            : Result.Failure(new DomainError(
                PredicadoDnfErrorCodes.ValorIncompativelComTipo,
                $"O valor da condição sobre '{condicao.Dado}' deve ser um booleano JSON."));

    private static Result ValidarValorNumerico(CondicaoDnf condicao)
    {
        if (condicao.Valor.ValueKind != JsonValueKind.Number)
        {
            return Result.Failure(new DomainError(
                PredicadoDnfErrorCodes.ValorIncompativelComTipo,
                $"O valor da condição sobre '{condicao.Dado}' deve ser um número JSON."));
        }

        return condicao.Valor.TryGetInt64(out _)
            ? Result.Success()
            : Result.Failure(new DomainError(
                PredicadoDnfErrorCodes.ValorIncompativelComTipo,
                $"O valor da condição sobre '{condicao.Dado}' deve ser um número inteiro (decimal é rejeitado)."));
    }

    private static Result ValidarValorCategorico(CondicaoDnf condicao, Func<string, bool> pertence, string foraDoDominio, Func<string, string> descrever)
    {
        // NENHUM_DE segue a mesma forma de lista de ALGUM_DE — negação, não muda a
        // validação de valor × domínio.
        if (condicao.Operador is Operador.AlgumDe or Operador.NenhumDe)
        {
            return ValidarValorDeAlgumDe(condicao, pertence, foraDoDominio, descrever);
        }

        return ValidarValorCategoricoEscalar(condicao, pertence, foraDoDominio, descrever);
    }

    private static Result ValidarValorCategoricoEscalar(CondicaoDnf condicao, Func<string, bool> pertence, string foraDoDominio, Func<string, string> descrever)
    {
        if (condicao.Valor.ValueKind != JsonValueKind.String)
        {
            return Result.Failure(new DomainError(
                PredicadoDnfErrorCodes.ValorIncompativelComTipo,
                $"O valor da condição sobre '{condicao.Dado}' deve ser uma string JSON."));
        }

        return ConferirValorCategorico(condicao, condicao.Valor.GetString()!, pertence, foraDoDominio, descrever);
    }

    private static Result ConferirValorCategorico(CondicaoDnf condicao, string valor, Func<string, bool> pertence, string foraDoDominio, Func<string, string> descrever) =>
        pertence(valor) ? Result.Success() : ValorForaDoDominio(condicao, [descrever(valor)], foraDoDominio);

    private static Result ValorForaDoDominio(CondicaoDnf condicao, string[] valores, string foraDoDominio)
    {
        string sujeito = valores.Length == 1 ? "O valor" : "Os valores";
        string detalhe = valores.Length == 1 ? foraDoDominio : PluralDoDominio(foraDoDominio);
        return Result.Failure(new DomainError(PredicadoDnfErrorCodes.ValorForaDoDominio,
            $"{sujeito} '{string.Join("', '", valores)}' da condição sobre '{condicao.Dado}' {detalhe}"));
    }

    private static string PluralDoDominio(string detalhe) => detalhe
        .Replace("não pertence", "não pertencem", StringComparison.Ordinal)
        .Replace("não é um valor admitido", "não são valores admitidos", StringComparison.Ordinal)
        .Replace("não está entre", "não estão entre", StringComparison.Ordinal);

    private static Result ValidarValorDeAlgumDe(CondicaoDnf condicao, Func<string, bool> pertence, string foraDoDominio, Func<string, string> descrever)
    {
        bool possuiItemNaoString = condicao.Valor.EnumerateArray()
            .Any(static item => item.ValueKind != JsonValueKind.String);

        if (possuiItemNaoString)
        {
            return Result.Failure(new DomainError(
                PredicadoDnfErrorCodes.ValorIncompativelComTipo,
                $"Os valores da condição ALGUM_DE sobre '{condicao.Dado}' devem ser strings JSON."));
        }

        return ConferirValoresCategoricos(condicao, pertence, foraDoDominio, descrever);
    }

    private static Result ConferirValoresCategoricos(CondicaoDnf condicao, Func<string, bool> pertence, string foraDoDominio, Func<string, string> descrever)
    {
        string[] valoresFora = condicao.Valor.EnumerateArray()
            .Select(static item => item.GetString()!)
            .Where(valor => !pertence(valor))
            .Select(descrever).ToArray();

        return valoresFora.Length == 0
            ? Result.Success()
            : ValorForaDoDominio(condicao, valoresFora, foraDoDominio);
    }
}
