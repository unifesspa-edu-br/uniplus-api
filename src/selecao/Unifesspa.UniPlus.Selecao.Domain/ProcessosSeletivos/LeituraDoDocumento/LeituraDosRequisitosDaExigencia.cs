namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os requisitos do arquivo que responde à exigência: os formatos aceitos, o tamanho máximo, o prazo de emissão e a validade.
/// As recusas dos blocos se acumulam; o tamanho máximo é conferido com a forma da exigência.
/// </summary>
internal static class LeituraDosRequisitosDaExigencia
{
    private const string CampoDosFormatos = "formatosPermitidos";

    internal static ParteLida<RequisitosDoDocumento> Ler(ExigenciaNoDocumento exigencia, PadraoDeArquivoDoTipo? padrao, FasesLidas fases)
    {
        ParteLida<FormatosPermitidos> formatos = exigencia.FormatosHerdados || exigencia.FormatosPermitidos is null
            ? ParteLida<FormatosPermitidos>.Ausente : Formatos(exigencia.FormatosPermitidos);
        ParteLida<PrazoDeEmissao> prazo = LeituraDoPrazoEDaValidadeDaExigencia.Prazo(exigencia.PrazoDeEmissao, fases);
        ParteLida<ValidadeDoDocumento> validade = LeituraDoPrazoEDaValidadeDaExigencia.Validade(exigencia.Validade, fases);
        Result<RequisitosDoDocumento>? requisitos = Declarar(exigencia, padrao, formatos, prazo.Valor, validade.Valor);
        FieldError[] recusas = [.. formatos.Recusas, .. (requisitos?.Errors ?? []),
            .. RequisitosDoDocumento.RecusasDoTamanhoQuandoOsFormatosForamRecusados(formatos.Recusas.Count > 0, exigencia.TamanhoDeclarado(), padrao), .. prazo.Recusas, .. validade.Recusas];
        bool cortada = prazo.Cortada || validade.Cortada || padrao is null;
        return recusas.Length > 0 || cortada
            ? new(null, recusas, cortada)
            : ParteLida<RequisitosDoDocumento>.Montada(requisitos!.Value!);
    }

    private static Result<RequisitosDoDocumento>? Declarar(ExigenciaNoDocumento exigencia, PadraoDeArquivoDoTipo? padrao,
        ParteLida<FormatosPermitidos> formatos, PrazoDeEmissao? prazo, ValidadeDoDocumento? validade) =>
        formatos.Recusas.Count > 0 || padrao is null ? null : RequisitosDoDocumento.Declarar(
            new(formatos.Valor, exigencia.TamanhoDeclarado()), padrao, prazo, validade);

    private static ParteLida<FormatosPermitidos> Formatos(FormatosPermitidosNoDocumento formatos)
    {
        Result<FormatosPermitidos> resultado = FormatosPermitidos.Criar(
            formatos.Qualquer, [.. formatos.Lista.Select(Entrada)]);
        return CompletarFormatos(resultado);
    }

    private static ParteLida<FormatosPermitidos> CompletarFormatos(Result<FormatosPermitidos> resultado) =>
        resultado.IsSuccess
            ? ParteLida<FormatosPermitidos>.Montada(resultado.Value!)
            : ParteLida<FormatosPermitidos>.Recusada(
                resultado.Errors.Select(erro => erro.NoCaminhoDe("lista").NoCaminhoDoItem(CampoDosFormatos)));

    // O formato ausente fica sem código, e a fábrica o recusa como formato não reconhecido.
    private static (string Formato, int? TamanhoMaximoBytesMax) Entrada(FormatoPermitidoNoDocumento formato) =>
        (CodigoDoValorLido.De(formato.Formato) ?? string.Empty, formato.TamanhoMaximoBytesMax);
}
