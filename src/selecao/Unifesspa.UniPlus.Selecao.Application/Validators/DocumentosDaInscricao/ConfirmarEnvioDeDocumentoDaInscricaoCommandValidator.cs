namespace Unifesspa.UniPlus.Selecao.Application.Validators.DocumentosDaInscricao;

using Commands.DocumentosDaInscricao;

using FluentValidation;

using Unifesspa.UniPlus.ArquivosEnviados;

public sealed class ConfirmarEnvioDeDocumentoDaInscricaoCommandValidator : AbstractValidator<ConfirmarEnvioDeDocumentoDaInscricaoCommand>
{
    public const int ETagMaxLength = 256;

    public ConfirmarEnvioDeDocumentoDaInscricaoCommandValidator()
    {
        RuleFor(x => x.ETag)
            .MaximumLength(ETagMaxLength)
            .WithMessage(ETagDoArmazenamento.MensagemDeEnvioNaoConfirmado);
    }
}
