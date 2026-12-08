namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// O que restringe o arquivo que o candidato envia para uma regra de documento: o prazo de emissão, a validade, os
/// formatos permitidos.
/// </summary>
internal sealed record EscritaDasRestricoesDoDocumento(
    PrazoDeEmissao? Prazo, ValidadeDoDocumento? Validade, ArquivoDeclaradoNaExigencia Arquivo, IReadOnlyList<FieldError> Recusas, bool FormatosInvalidos)
{
    /// <summary>Resolve as restrições na ordem de prazo, validade e formatos, juntando todas as recusas.</summary>
    public static EscritaDasRestricoesDoDocumento Resolver(ItemDocumentoExigidoInput documento)
    {
        Result<PrazoDeEmissao?> prazo = EscritaDoPrazoEDaValidadeDoDocumento.Prazo(documento.PrazoDeEmissao());
        Result<ValidadeDoDocumento?> validade = EscritaDoPrazoEDaValidadeDoDocumento.Validade(documento.Validade());
        Result<FormatosPermitidos>? formatos = documento.FormatosPermitidos() is { } declarados
            ? EscritaDosFormatosPermitidos.Resolver(declarados) : null;
        List<FieldError> recusa = [.. prazo.Errors, .. validade.Errors,
            .. (formatos?.Errors ?? []).Select(erro => erro.NoCaminhoDoItem("requisitos.formatosPermitidos"))];
        return new(prazo.Value, validade.Value, new(formatos?.Value, documento.TamanhoMaximoBytes()), recusa, formatos?.IsFailure == true);
    }

    public Result<RequisitosDoDocumento> Requisitos(PadraoDeArquivoDoTipo padrao) =>
        RequisitosDoDocumento.Declarar(Arquivo, padrao, Prazo, Validade);
}
