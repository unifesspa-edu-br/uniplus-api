namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.Entities.ConferenciaDaDefinicaoDoDado;

/// <summary>
/// As conferências dos valores de domínio de um dado categórico do administrador (ADR-0116): o estado
/// do dado que os comporta, o valor novo, os textos e a ordem. Só confere e devolve as recusas, cada
/// uma no seu campo (ADR-0125); quem grava é o agregado.
/// </summary>
internal static class ConferenciaDosValoresDoDado
{
    private static readonly CampoDeCodigo Codigo = new(
        "Código do valor de domínio", DadoValorDominio.CodigoMaxLength,
        DadoValorDominioErrorCodes.CodigoObrigatorio, DadoValorDominioErrorCodes.CodigoFormatoInvalido);

    /// <summary>
    /// As recusas de estado comuns a tudo que mexe nos valores: só o dado do administrador, categórico,
    /// de fonte global e que não seja agregado tem valores próprios.
    /// </summary>
    internal static DomainError? RecusaDeEstado(
        DomainError? recusaDoDadoDeSistema, TipoDoDado dominio, string? membroAgregado, FonteValoresDado? fonteValores) =>
        recusaDoDadoDeSistema
        ?? (dominio != TipoDoDado.Opcao ? RecusaForaDeCategorico : null)
        ?? (membroAgregado is { } membro ? RecusaDeAgregado(membro) : null)
        ?? (fonteValores != FonteValoresDado.Catalogo ? RecusaForaDeFonteGlobal : null);

    internal static Result<NovoValorDoDado> ConferirNovo(
        string codigo, string? descricao, string? orientacao, int? ordem, OrigemDado origem, IReadOnlyCollection<string> existentes)
    {
        Result<TextosDoValor> textos = ConferirTextos(origem, descricao, orientacao);
        List<FieldError> erros = [.. Presentes(RecusaDoCodigo(codigo, existentes)), .. textos.Errors, .. Presentes(RecusaDaOrdem(ordem))];
        return erros.Count == 0 && ordem is { } valor
            ? Result<NovoValorDoDado>.Success(new NovoValorDoDado(codigo, textos.Value, valor))
            : Result<NovoValorDoDado>.ValidationFailure(erros);
    }

    /// <summary>A descrição e a orientação aparadas; as recusas acumulam, cada uma no seu campo (ADR-0125).</summary>
    internal static Result<TextosDoValor> ConferirTextos(OrigemDado? origem, string? descricao, string? orientacao)
    {
        string? descricaoAparada = AparadoOuNulo(descricao);
        string? orientacaoAparada = AparadoOuNulo(orientacao);
        List<FieldError> erros = [.. Presentes(RecusaDaDescricao(descricaoAparada, origem), RecusaDaOrientacao(orientacaoAparada))];
        return erros.Count > 0
            ? Result<TextosDoValor>.ValidationFailure(erros)
            : Result<TextosDoValor>.Success(new TextosDoValor(descricaoAparada, orientacaoAparada));
    }

    /// <summary>
    /// A ordem pela lista completa de códigos — ativos e desativados. A lista que deixa um valor de
    /// fora, repete um código ou cita um código que o dado não tem é recusada inteira, e as faltas
    /// acumulam. A lista ausente ou nula é recusada como obrigatória. Devolve os códigos como informados, na ordem recebida.
    /// </summary>
    internal static Result<string[]> ConferirOrdem(IReadOnlyList<string>? codigosEmOrdem, IReadOnlyCollection<string> existentes) =>
        RecusaDaOrdemAusente(codigosEmOrdem) is { } ausente
            ? Result<string[]>.ValidationFailure([ausente])
            : ConferirOrdemInformada([.. codigosEmOrdem!.Select(static c => c ?? string.Empty)], existentes);

    /// <summary>A lista de códigos ausente ou nula é recusada como obrigatória; a vazia é uma lista informada.</summary>
    internal static FieldError? RecusaDaOrdemAusente(IReadOnlyList<string>? codigosEmOrdem) =>
        codigosEmOrdem is null
            ? Recusa("codigos", CodigosDeValidacao.Obrigatorio, "Informe os códigos dos valores na ordem desejada.")
            : null;

    private static Result<string[]> ConferirOrdemInformada(string[] informados, IReadOnlyCollection<string> existentes)
    {
        List<FieldError> erros =
        [
            .. Presentes(
                RecusaDeCodigoEmBranco(informados),
                RecusaDeCodigosDesconhecidos(informados, existentes),
                RecusaDeCodigosRepetidos(informados),
                RecusaDeValoresAusentes(informados, existentes)),
        ];

        return erros.Count > 0 ? Result<string[]>.ValidationFailure(erros) : Result<string[]>.Success(informados);
    }

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));

    private static FieldError? RecusaDaOrdem(int? ordem) => ordem switch
    {
        null => Recusa("ordem", CodigosDeValidacao.Obrigatorio, "Informe a ordem do valor de domínio."),
        < 0 => Recusa("ordem", DadoValorDominioErrorCodes.OrdemInvalida, "Ordem do valor de domínio não pode ser negativa."),
        _ => null,
    };

    private static string? AparadoOuNulo(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static DomainError RecusaForaDeCategorico { get; } = new(
        DadoValorDominioErrorCodes.NaoPermitidoForaDeCategorico,
        "Só dado categórico tem valores de domínio próprios.");

    private static DomainError RecusaDeAgregado(string membro) => new(
        DadoCandidatoErrorCodes.AgregadoNaoTemValoresProprios,
        $"Os valores do agregado são os do dado de membro '{membro}'; mantenha-os nele.");

    private static DomainError RecusaForaDeFonteGlobal { get; } = new(
        DadoValorDominioErrorCodes.NaoPermitidoForaDeFonteGlobal,
        "Valores de domínio só são declarados no catálogo quando a fonte dos valores é global; "
        + "nas demais fontes, os valores vêm do processo.");

    private static FieldError? RecusaDoCodigo(string codigo, IReadOnlyCollection<string> existentes) =>
        Codigo.Recusa(codigo, "codigo")
        ?? (existentes.Contains(codigo, StringComparer.Ordinal)
            ? Recusa("codigo", DadoValorDominioErrorCodes.CodigoDuplicado,
                "Já existe um valor de domínio com este código neste dado.")
            : null);

    private static FieldError? RecusaDaDescricao(string? descricao, OrigemDado? origem) => descricao switch
    {
        { Length: > DadoValorDominio.DescricaoMaxLength } => Recusa("descricao", DadoValorDominioErrorCodes.DescricaoTamanho,
            $"Descrição do valor de domínio deve ter no máximo {DadoValorDominio.DescricaoMaxLength} caracteres."),
        null when origem == OrigemDado.Declarado => Recusa("descricao", DadoValorDominioErrorCodes.DescricaoObrigatoria,
            "Descrição do valor de domínio é obrigatória quando a origem do dado é DECLARADO."),
        _ => null,
    };

    private static FieldError? RecusaDaOrientacao(string? orientacao) =>
        orientacao is { Length: > DadoValorDominio.OrientacaoMaxLength }
            ? Recusa("orientacao", DadoValorDominioErrorCodes.OrientacaoTamanho,
                $"Orientação do valor de domínio deve ter no máximo {DadoValorDominio.OrientacaoMaxLength} caracteres.")
            : null;

    private static FieldError? RecusaDeCodigoEmBranco(string[] informados) =>
        informados.Any(string.IsNullOrWhiteSpace)
            ? Recusa("codigos", DadoValorDominioErrorCodes.OrdemComCodigoDesconhecido,
                "A ordem tem um código em branco; informe o código de cada valor do dado.")
            : null;

    private static FieldError? RecusaDeCodigosDesconhecidos(string[] informados, IReadOnlyCollection<string> existentes)
    {
        string[] estranhos = [.. informados.Where(c => !string.IsNullOrWhiteSpace(c) && !existentes.Contains(c, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal)];
        return estranhos.Length > 0
            ? Recusa("codigos", DadoValorDominioErrorCodes.OrdemComCodigoDesconhecido, "A ordem contém códigos que não pertencem aos valores do dado.")
            : null;
    }

    private static FieldError? RecusaDeCodigosRepetidos(string[] informados)
    {
        string[] repetidos = [.. informados.Where(static c => !string.IsNullOrWhiteSpace(c)).GroupBy(static c => c, StringComparer.Ordinal)
            .Where(static g => g.Count() > 1).Select(static g => g.Key)];
        return repetidos.Length > 0
            ? Recusa("codigos", DadoValorDominioErrorCodes.OrdemComCodigoRepetido, "A ordem não pode repetir códigos de valores.")
            : null;
    }

    private static FieldError? RecusaDeValoresAusentes(string[] informados, IReadOnlyCollection<string> existentes)
    {
        HashSet<string> informadosSet = new(informados, StringComparer.Ordinal);
        string[] ausentes = [.. existentes.Where(c => !informadosSet.Contains(c)).Order(StringComparer.Ordinal)];
        return ausentes.Length > 0
            ? Recusa("codigos", DadoValorDominioErrorCodes.OrdemSemTodosOsValores,
                $"A ordem deve trazer todos os valores do dado, ativos e desativados; faltam: {string.Join(", ", ausentes)}.")
            : null;
    }
}
