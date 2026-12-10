namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Validators.DocumentosDaInscricao;

using AwesomeAssertions;

using FluentValidation.Results;

using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Validators.DocumentosDaInscricao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConfirmarEnvioTextoTests
{
    [Fact]
    public void Validar_ComprovanteLongo_ExplicaComoProsseguir()
    {
        ConfirmarEnvioDeDocumentoDaInscricaoCommand comando = new ConfirmarEnvioDeDocumentoDaInscricaoCommand(Guid.NewGuid(), Guid.NewGuid(), new string('a', 257));
        ValidationResult resultado = new ConfirmarEnvioDeDocumentoDaInscricaoCommandValidator().Validate(comando);

        string mensagem = resultado.Errors.Should().ContainSingle().Subject.ErrorMessage;
        TextoSemTermosTecnicosDeTeste.Conferir(mensagem, "Não foi possível confirmar o envio do arquivo. Envie o arquivo de novo.");
    }
}
