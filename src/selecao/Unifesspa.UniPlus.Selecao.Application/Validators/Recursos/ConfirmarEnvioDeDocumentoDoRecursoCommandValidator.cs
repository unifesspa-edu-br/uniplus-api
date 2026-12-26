namespace Unifesspa.UniPlus.Selecao.Application.Validators.Recursos;

using FluentValidation;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Validators.DocumentosDaInscricao;

public sealed class ConfirmarEnvioDeDocumentoDoRecursoCommandValidator : AbstractValidator<ConfirmarEnvioDeDocumentoDoRecursoCommand>
{
    public ConfirmarEnvioDeDocumentoDoRecursoCommandValidator() =>
        RuleFor(static command => command.ETag)
            .MaximumLength(ConfirmarEnvioDeDocumentoDaInscricaoCommandValidator.ETagMaxLength)
            .WithMessage(ETagDoArmazenamento.MensagemDeEnvioNaoConfirmado);
}
