namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Códigos de erro de domínio de <see cref="Entities.DadoValorDominio"/> — o valor
/// individual de um categórico estático do catálogo de dados (ADR-0116), prefixados
/// por <c>DadoValorDominio.</c>. Mapeados para 422 Unprocessable Entity em
/// <c>ConfiguracaoDomainErrorRegistration</c> (nenhum é 404: o valor não é
/// endereçado isoladamente, só através do <c>DadoCandidato</c> pai).
/// </summary>
/// <remarks>
/// Alcançáveis ao acrescentar, corrigir ou reordenar valores a um dado do administrador; o valor do dado de sistema nasce
/// só pelo seed.
/// </remarks>
public static class DadoValorDominioErrorCodes
{
    /// <summary>O dado pai não é categórico — só um categórico admite valores de domínio.</summary>
    public const string NaoPermitidoForaDeCategorico = "DadoValorDominio.NaoPermitidoForaDeCategorico";

    /// <summary>O dado pai não tem fonte global — os valores dele vêm do processo, não do catálogo.</summary>
    public const string NaoPermitidoForaDeFonteGlobal = "DadoValorDominio.NaoPermitidoForaDeFonteGlobal";

    public const string CodigoObrigatorio = "DadoValorDominio.CodigoObrigatorio";
    public const string CodigoFormatoInvalido = "DadoValorDominio.CodigoFormatoInvalido";

    /// <summary>Código já usado por um irmão do mesmo <c>DadoCandidato</c> (comparação ordinal).</summary>
    public const string CodigoDuplicado = "DadoValorDominio.CodigoDuplicado";

    /// <summary>Descrição ausente quando o dado pai é <see cref="Enums.OrigemDado.Declarado"/>.</summary>
    public const string DescricaoObrigatoria = "DadoValorDominio.DescricaoObrigatoria";
    public const string DescricaoTamanho = "DadoValorDominio.DescricaoTamanho";
    public const string OrientacaoTamanho = "DadoValorDominio.OrientacaoTamanho";
    public const string OrdemInvalida = "DadoValorDominio.OrdemInvalida";

    /// <summary>A ordem cita um código que o dado não tem.</summary>
    public const string OrdemComCodigoDesconhecido = "DadoValorDominio.OrdemComCodigoDesconhecido";

    /// <summary>A ordem repete um código.</summary>
    public const string OrdemComCodigoRepetido = "DadoValorDominio.OrdemComCodigoRepetido";

    /// <summary>A ordem deixa de fora um valor do dado, ativo ou desativado.</summary>
    public const string OrdemSemTodosOsValores = "DadoValorDominio.OrdemSemTodosOsValores";

    public const string NaoEncontrado = "DadoValorDominio.NaoEncontrado";
    public const string JaAtivo = "DadoValorDominio.JaAtivo";
    public const string JaDesativado = "DadoValorDominio.JaDesativado";
}
