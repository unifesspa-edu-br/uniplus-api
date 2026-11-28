namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a consulta de conformidade legal do rascunho exige da identificação para avaliar as obrigatoriedades: o tipo de processo,
/// que escolhe as regras vigentes, e a origem dos candidatos, que decide de onde vem o dia de referência quando nenhuma fase coleta
/// inscrição. Cada recusa aponta o campo no documento. A identificação incompleta de outro modo não impede a consulta.
/// </summary>
public static class IdentificacaoNaConformidadeLegal
{
    /// <summary>
    /// A recusa do tipo de processo: o tipo que o documento não traz, ou, se o documento o cita e a leitura o recusou, só a causa da
    /// leitura. Vazia quando o tipo está declarado.
    /// </summary>
    public static IReadOnlyList<FieldError> RecusasDoTipoDeProcesso(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        if (configuracao.Identidade.TipoProcesso is not null)
        {
            return [];
        }

        FieldError[] daLeitura = [.. configuracao.Origem.PartesRecusadas
            .Where(static parte => parte.Caminho == IdentidadeDoProcessoDeclarada.CampoDoTipoDeProcesso)
            .Select(static parte => parte.Causa)];

        return daLeitura.Length > 0
            ? daLeitura
            : NoDocumento(CompletudeDaIdentificacao.RecusaDoTipoDeProcesso(configuracao), configuracao.Origem);
    }

    /// <summary>A recusa da origem dos candidatos que o documento não traz; vazia quando a origem está declarada.</summary>
    public static IReadOnlyList<FieldError> RecusasDaOrigemDosCandidatos(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return NoDocumento(CompletudeDaIdentificacao.RecusaDaOrigemDosCandidatos(configuracao), configuracao.Origem);
    }

    private static IReadOnlyList<FieldError> NoDocumento(FieldError? recusa, OrigemNoDocumento origem) =>
        recusa is null ? [] : PonteiroNoDocumento.Converter([recusa], origem);
}
